using Server.Models;

namespace Server.Services;

public class OrderService
{
    private readonly List<Order> _orders = new();

    private readonly List<Dish> _dishes = new()
    {
        new Dish
        {
            Id = 1,
            Name = "Pizza Margherita",
            Price = 10.50m,
            RestaurantId = 1,
            AvailableQuantity = 1
        },
        new Dish
        {
            Id = 2,
            Name = "Burger",
            Price = 8.90m,
            RestaurantId = 1,
            AvailableQuantity = 10
        },
        new Dish
        {
            Id = 3,
            Name = "Pasta Carbonara",
            Price = 11.20m,
            RestaurantId = 2,
            AvailableQuantity = 10
        }
    };

    private readonly object _syncObject = new();

    private int _nextOrderId = 1;

    public Order CreateOrder(int customerId, int restaurantId)
    {
        if (customerId <= 0)
            throw new ArgumentException(
                "Некорректный ID клиента.");

        if (restaurantId <= 0)
            throw new ArgumentException(
                "Некорректный ID ресторана.");

        var order = new Order
        {
            Id = _nextOrderId++,
            CustomerId = customerId,
            RestaurantId = restaurantId,
            Status = "Created"
        };

        _orders.Add(order);

        return order;
    }

    public async Task<Order> AddDish(
        int orderId,
        int dishId)
    {
        var order = _orders.FirstOrDefault(
            x => x.Id == orderId);

        if (order == null)
            throw new KeyNotFoundException(
                "Заказ не найден.");

        if (order.Status == "Cancelled")
            throw new InvalidOperationException(
                "Нельзя добавить блюдо в отмененный заказ.");

        var dish = _dishes.FirstOrDefault(
            x => x.Id == dishId);

        if (dish == null)
            throw new KeyNotFoundException(
                "Блюдо не найдено.");

        if (dish.RestaurantId != order.RestaurantId)
            throw new InvalidOperationException(
                "Блюдо принадлежит другому ресторану.");

        await Task.Delay(5000);

        lock (_syncObject)
        {
            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss.fff}] " +
                $"Order {orderId} → LOCK");

            try
            {
                Console.WriteLine(
                    $"[{DateTime.Now:HH:mm:ss.fff}] " +
                    $"Order {orderId} → " +
                    $"Available = {dish.AvailableQuantity}");

                if (dish.AvailableQuantity <= 0)
                {
                    Console.WriteLine(
                        $"[{DateTime.Now:HH:mm:ss.fff}] " +
                        $"Order {orderId} → FAIL");

                    throw new InvalidOperationException(
                        "Блюдо закончилось.");
                }

                dish.AvailableQuantity--;

                order.Dishes.Add(dish);

                Console.WriteLine(
                    $"[{DateTime.Now:HH:mm:ss.fff}] " +
                    $"Order {orderId} → SUCCESS");

                Console.WriteLine(
                    $"[{DateTime.Now:HH:mm:ss.fff}] " +
                    $"Order {orderId} → " +
                    $"Remaining = {dish.AvailableQuantity}");

                return order;
            }
            finally
            {
                Console.WriteLine(
                    $"[{DateTime.Now:HH:mm:ss.fff}] " +
                    $"Order {orderId} → UNLOCK");
            }
        }
    }

    public Order CancelOrder(int orderId)
    {
        var order = _orders.FirstOrDefault(
            x => x.Id == orderId);

        if (order == null)
            throw new KeyNotFoundException(
                "Заказ не найден.");

        if (order.Status == "Cancelled")
            throw new InvalidOperationException(
                "Заказ уже отменен.");

        order.Status = "Cancelled";

        return order;
    }

    public Order AssignDelivery(
        int orderId,
        string address)
    {
        if (string.IsNullOrWhiteSpace(address))
            throw new ArgumentException(
                "Адрес доставки не указан.");

        var order = _orders.FirstOrDefault(
            x => x.Id == orderId);

        if (order == null)
            throw new KeyNotFoundException(
                "Заказ не найден.");

        if (order.Status == "Cancelled")
            throw new InvalidOperationException(
                "Нельзя назначить доставку отмененному заказу.");

        order.Delivery = new Delivery
        {
            Id = order.Id,
            OrderId = order.Id,
            Address = address,
            Status = "Assigned"
        };

        return order;
    }
}