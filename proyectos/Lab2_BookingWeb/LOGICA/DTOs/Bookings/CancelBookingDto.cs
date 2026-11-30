namespace LOGICA.DTOs.Bookings;

public class CancelBookingDto
{
    public long BookingId { get; set; }
    public string Reason { get; set; } = string.Empty;
}
