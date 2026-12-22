using Microsoft.EntityFrameworkCore;
namespace ShopBilling.Data;

public class Product
{
    public int Id { get; set; }
    public string Barcode { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Price { get; set; }   // selling price (MRP, GST included)
    public decimal Cost { get; set; }
    public int Gst { get; set; } = 18;
    public int Stock { get; set; }
    public int MinStock { get; set; } = 5;
    public Product Copy() => (Product)MemberwiseClone();
}

public class Bill
{
    public int Id { get; set; }
    public string No { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string Customer { get; set; } = "";
    public decimal SubTotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Taxable { get; set; }
    public decimal GstAmount { get; set; }
    public decimal Total { get; set; }
    public decimal Cash { get; set; }
    public decimal Upi { get; set; }
    public decimal Card { get; set; }
    public decimal Due { get; set; }
    public List<BillLine> Lines { get; set; } = new();
}

public class BillLine
{
    public int Id { get; set; }
    public int BillId { get; set; }
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public int Gst { get; set; }
    public int Qty { get; set; }
    public decimal Mrp { get; set; }
    public decimal Price { get; set; }
}

public class HeldBill
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Customer { get; set; } = "";
    public decimal Discount { get; set; }
    public int Items { get; set; }
    public decimal Total { get; set; }
    public string CartJson { get; set; } = "[]";
}

public class PurchaseBill
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Supplier { get; set; } = "";
    public string InvoiceNo { get; set; } = "";
    public decimal Total { get; set; }
    public List<PurchaseLine> Lines { get; set; } = new();
}

public class PurchaseLine
{
    public int Id { get; set; }
    public int PurchaseBillId { get; set; }
    public int ProductId { get; set; }
    public int Qty { get; set; }
    public decimal Cost { get; set; }
}

public class AppDb(DbContextOptions<AppDb> o) : DbContext(o)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<HeldBill> HeldBills => Set<HeldBill>();
    public DbSet<PurchaseBill> Purchases => Set<PurchaseBill>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<Product>().HasIndex(p => p.Barcode);
        m.Entity<Bill>().HasIndex(b => b.No).IsUnique();
    }
}

public static class Seed
{
    public static void Run(AppDb db)
    {
        if (db.Products.Any()) return;
        db.Products.AddRange(
            new Product { Barcode = "8901030865278", Name = "Colgate toothpaste 100g", Price = 65, Cost = 52, Gst = 18, Stock = 24, MinStock = 6 },
            new Product { Barcode = "8901058852318", Name = "Maggi noodles 70g", Price = 14, Cost = 11.5m, Gst = 12, Stock = 60, MinStock = 20 },
            new Product { Barcode = "8901719101540", Name = "Toor dal 1kg", Price = 165, Cost = 140, Gst = 5, Stock = 18, MinStock = 5 },
            new Product { Barcode = "8901491101837", Name = "Lay's chips 50g", Price = 20, Cost = 16, Gst = 12, Stock = 30, MinStock = 10 },
            new Product { Barcode = "8901233003546", Name = "Dettol soap 75g", Price = 42, Cost = 34, Gst = 18, Stock = 4, MinStock = 6 });
        db.SaveChanges();
    }
}
