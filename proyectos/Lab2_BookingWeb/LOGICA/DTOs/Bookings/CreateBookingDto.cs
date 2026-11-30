namespace LOGICA.DTOs.Bookings;

public class CreateBookingDto
{
    public int ResourceId { get; set; }
    public int UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Purpose { get; set; }
    public DateTime StartDateTimeLocal { get; set; } = DateTime.Today.AddHours(9);
    public DateTime EndDateTimeLocal { get; set; } = DateTime.Today.AddHours(11);
}
