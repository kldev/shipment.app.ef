namespace Shipment.Web.Presentation;

/// <summary>From how many minutes a wait stands out, the same on the dashboard and on the lists.</summary>
public static class Waiting
{
    private const int PackMinutes = 15;
    private const int CourierMinutes = 10;

    public static bool TooLongToPack(int minutes) => minutes >= PackMinutes;

    public static bool TooLongForCourier(int minutes) => minutes >= CourierMinutes;
}
