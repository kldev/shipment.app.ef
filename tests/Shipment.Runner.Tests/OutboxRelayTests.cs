using Shipment.Messaging.Contracts;
using Shipment.Runner.Tests.Support;
using Wolverine;
using Wolverine.Tracking;

namespace Shipment.Runner.Tests;

/// <summary>The relay of messaging.outbox_messages: what it does with a message twice, and with one it cannot read.</summary>
[Trait("verify", "runner")]
[Collection(RunnerCollection.Name)]
public sealed class OutboxRelayTests(RunnerFixture runner)
{
    [Fact]
    public async Task An_event_relayed_twice_changes_nothing_the_second_time()
    {
        var trip = await Trip.PlaceAsync(runner);
        await trip.LedgerOfAsync(1);
        await trip.PackAsync(1);
        var booked = await trip.LedgerOfAsync(5);
        var shipment = await trip.ShipmentAsync();

        // Ends only when every handler has finished with the second delivery.
        var session = await runner
            .Services.TrackActivity(TimeSpan.FromSeconds(30))
            .IncludeExternalTransports()
            .ExecuteAndWaitAsync(RelayAgainAsync);

        Assert.Contains(session.Executed.MessagesOf<OrderPicked>(), m => m.OrderId == trip.OrderId);
        Assert.Equal(booked, await trip.LedgerAsync());
        Assert.Equal(shipment.Id, Assert.Single(await trip.ShipmentsAsync()).Id);

        Task RelayAgainAsync(IMessageContext _) => RelayPickedAgainAsync(trip.OrderId);
    }

    [Theory]
    [InlineData("from-a-later-version", "{}")]
    [InlineData("order-placed", "[]")]
    public async Task A_message_it_cannot_read_is_left_for_a_person_and_blocks_nobody(
        string type,
        string payload
    )
    {
        var id = Guid.CreateVersion7();
        // Older than anything else: first in every batch.
        await runner.SqlAsync<object>(
            """
            INSERT INTO messaging.outbox_messages (id, message_type, payload, occurred_at, attempts)
            VALUES ($1, $2, $3::jsonb, now() - interval '1 day', 0)
            """,
            id,
            type,
            payload
        );

        await (await Trip.PlaceAsync(runner)).LedgerOfAsync(1);

        var left = await RunnerFixture.EventuallyAsync(
            () =>
                runner.SqlAsync<string>(
                    """
                    SELECT last_error FROM messaging.outbox_messages
                    WHERE id = $1 AND processed_at IS NULL AND attempts = 10
                    """,
                    id
                ),
            error => error is not null,
            "ten attempts"
        );
        Assert.Contains("unreadable payload", left);
    }

    /// <summary>Puts the order's order-picked back in the outbox and waits until the relay has taken it.</summary>
    private async Task RelayPickedAgainAsync(Guid orderId)
    {
        await runner.SqlAsync<object>(
            """
            UPDATE messaging.outbox_messages SET processed_at = NULL
            WHERE message_type = 'order-picked' AND payload->>'orderId' = $1
            """,
            orderId.ToString()
        );
        await RunnerFixture.EventuallyAsync(
            () =>
                runner.SqlAsync<long>(
                    """
                    SELECT count(*) FROM messaging.outbox_messages
                    WHERE message_type = 'order-picked' AND payload->>'orderId' = $1
                      AND processed_at IS NOT NULL AND attempts = 2
                    """,
                    orderId.ToString()
                ),
            relayed => relayed == 1,
            "the event relayed again"
        );
    }
}
