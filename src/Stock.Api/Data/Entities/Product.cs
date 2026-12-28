namespace StockApi.Data.Entities;

public class Product
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int StockQuantity { get; set; }
}
