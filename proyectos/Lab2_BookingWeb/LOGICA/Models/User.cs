namespace LOGICA.Models;

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Role { get; set; } = "Employee"; // Admin, Operator, Employee
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }

    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}
