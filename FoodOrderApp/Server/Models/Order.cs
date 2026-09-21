namespace Server.Models;

public class Order
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int RestaurantId { get; set; }

    public List<Dish> Dishes { get; set; } = new();

    public string Status { get; set; } = "Created";

    public Delivery? Delivery { get; set; }

    public decimal TotalPrice =>
        Dishes.Sum(d => d.Price);
}