using Shipment.Domain.Common;
using Shipment.Domain.Ordering;

namespace Shipment.Application.Ordering;

public sealed record OrderRow(
    Guid Id,
    string Code,
    OrderStatus Status,
    Guid CustomerId,
    string CustomerName,
    Guid AddressId,
    string AddressLabel,
    string AddressLine,
    string AddressCity,
    string AddressPostcode,
    string? AddressNotes,
    decimal AddressLatitude,
    decimal AddressLongitude,
    Guid PartnerId,
    string PartnerName,
    Guid PickupPointId,
    string PickupPointName,
    string PickupAddressLine,
    decimal PickupLatitude,
    decimal PickupLongitude,
    int DistanceM,
    long DeliveryFeeMinor,
    long GoodsOrderedMinor,
    long? GoodsPickedMinor,
    long TotalMinor,
    string Currency,
    int LineCount,
    int ItemCount,
    int MissingLines,
    int WeightG,
    SizeClass? LargestSizeClass,
    bool AgeRestricted,
    string? CancelReason,
    string? FailureReason,
    int TipPercent,
    long TipMinor,
    DateTimeOffset PlacedAt,
    DateTimeOffset? PickingStartedAt,
    DateTimeOffset? ReadyAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset? DeliveredAt,
    DateTimeOffset? FailedAt,
    int WaitingMinutes,
    uint RowVersion
);

public sealed record OrderLineRow(
    Guid OrderId,
    int LineNo,
    Guid ProductId,
    string Sku,
    string Name,
    long UnitPriceMinor,
    int Quantity,
    int? PickedQuantity,
    int? MissingQuantity,
    long LineTotalMinor,
    int WeightG,
    SizeClass SizeClass,
    bool AgeRestricted
);

/// <summary>An order's sums over its lines - as picked once picking ended, as ordered before.</summary>
internal static class OrderRows
{
    extension(Order o)
    {
        public OrderRow ToRow(DateTimeOffset now)
        {
            var counted = o
                .Lines.Select(l => (Line: l, Quantity: l.PickedQuantity ?? l.Quantity))
                .ToList();
            var carried = counted.Where(c => c.Quantity > 0).ToList();
            return new OrderRow(
                o.Id,
                o.Code,
                o.Status,
                o.CustomerId,
                o.CustomerName,
                o.AddressId,
                o.AddressLabel,
                o.AddressLine,
                o.AddressCity,
                o.AddressPostcode,
                o.AddressNotes,
                o.AddressLatitude,
                o.AddressLongitude,
                o.PartnerId,
                o.PartnerName,
                o.PickupPointId,
                o.PickupPointName,
                o.PickupAddressLine,
                o.PickupLatitude,
                o.PickupLongitude,
                o.DistanceM,
                o.DeliveryFeeMinor,
                o.GoodsOrderedMinor,
                o.GoodsPickedMinor,
                (o.GoodsPickedMinor ?? o.GoodsOrderedMinor) + o.DeliveryFeeMinor + o.TipMinor,
                Order.Currency,
                o.Lines.Count,
                counted.Sum(c => c.Quantity),
                o.Lines.Count(l => l.PickedQuantity < l.Quantity),
                counted.Sum(c => c.Line.WeightG * c.Quantity),
                carried.Count == 0 ? null : carried.Max(c => c.Line.SizeClass),
                carried.Any(c => c.Line.AgeRestricted),
                o.CancelReason,
                o.FailureReason,
                o.TipPercent,
                o.TipMinor,
                o.PlacedAt,
                o.PickingStartedAt,
                o.ReadyAt,
                o.CancelledAt,
                o.DeliveredAt,
                o.FailedAt,
                (int)Math.Round((now - o.PlacedAt).TotalMinutes),
                o.Version
            );
        }
    }

    extension(OrderLine l)
    {
        public OrderLineRow ToRow() =>
            new(
                l.OrderId,
                l.LineNo,
                l.ProductId,
                l.Sku,
                l.Name,
                l.UnitPriceMinor,
                l.Quantity,
                l.PickedQuantity,
                l.PickedQuantity is { } picked ? l.Quantity - picked : null,
                l.UnitPriceMinor * (l.PickedQuantity ?? l.Quantity),
                l.WeightG,
                l.SizeClass,
                l.AgeRestricted
            );
    }
}
