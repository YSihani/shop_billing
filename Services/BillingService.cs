using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopBilling.Data;
namespace ShopBilling.Services;

public static class Fmt
{
    static readonly CultureInfo In = new("en-IN");
    public static string Rs(decimal v) => "₹" + v.ToString("N2", In);
}

public class CartLine
{
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public int Gst { get; set; }
    public int Qty { get; set; } = 1;
    public decimal Mrp { get; set; }
    public decimal Cost { get; set; }
    public decimal Price { get; set; }
    public int Stock { get; set; }
}

public record Totals(decimal Sub, decimal Disc, decimal Total, decimal Taxable, decimal Gst);

/// <summary>The bill being built on the counter. Scoped per browser session.</summary>
public class CartState
{
    public List<CartLine> Lines { get; set; } = new();
    public decimal? Discount { get; set; }
    public string Customer { get; set; } = "";
    public decimal? Cash { get; set; }
    public decimal? Upi { get; set; }
    public decimal? Card { get; set; }

    public Totals Calc()
    {
        var sub = Lines.Sum(l => l.Qty * l.Price);
        var d = Math.Min(Discount ?? 0, sub);
        var tot = sub - d;
        var r = sub == 0 ? 0 : tot / sub;
        decimal tx = 0, g = 0;
        foreach (var l in Lines)
        {
            var amt = l.Qty * l.Price * r;
            var t = amt / (1 + l.Gst / 100m);   // prices are GST-inclusive
            tx += t; g += amt - t;
        }
        return new(Math.Round(sub, 2), Math.Round(d, 2), Math.Round(tot, 2), Math.Round(tx, 2), Math.Round(g, 2));
    }

    public void Clear() { Lines = new(); Discount = null; Customer = ""; Cash = Upi = Card = null; }
}

public class DayReport
{
    public int Count;
    public decimal Sales, Gst, Discount, Cash, Upi, Card, Due, Purchases;
    public List<(string Name, int Qty)> Top = new();
    public List<Product> Low = new();
}

public class BillingService(IDbContextFactory<AppDb> f)
{
    // ---------- products ----------
    public async Task<List<Product>> ProductsAsync(string? q = null, int? take = null)
    {
        await using var db = await f.CreateDbContextAsync();
        var qry = db.Products.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var like = $"%{q.Trim()}%";
            qry = qry.Where(p => EF.Functions.Like(p.Name, like) || EF.Functions.Like(p.Barcode, like));
        }
        qry = qry.OrderBy(p => p.Name);
        if (take != null) qry = qry.Take(take.Value);
        return await qry.ToListAsync();
    }

    public async Task<Product?> ByBarcodeAsync(string code)
    {
        await using var db = await f.CreateDbContextAsync();
        return await db.Products.FirstOrDefaultAsync(p => p.Barcode == code);
    }

    public async Task<Product?> FindExactAsync(string token)
    {
        await using var db = await f.CreateDbContextAsync();
        var t = token.Trim().ToLower();
        return await db.Products.FirstOrDefaultAsync(p => p.Barcode == token.Trim() || p.Name.ToLower() == t);
    }

    public async Task SaveProductAsync(Product p)
    {
        if (string.IsNullOrWhiteSpace(p.Name)) throw new InvalidOperationException("Enter a product name.");
        p.Name = p.Name.Trim(); p.Barcode = (p.Barcode ?? "").Trim();
        await using var db = await f.CreateDbContextAsync();
        if (p.Barcode != "" && await db.Products.AnyAsync(x => x.Barcode == p.Barcode && x.Id != p.Id))
            throw new InvalidOperationException("That barcode already belongs to another product.");
        if (p.Id == 0) db.Products.Add(p); else db.Products.Update(p);
        await db.SaveChangesAsync();
    }

    public async Task DeleteProductAsync(int id)
    {
        await using var db = await f.CreateDbContextAsync();
        await db.Products.Where(p => p.Id == id).ExecuteDeleteAsync();
    }

    // ---------- billing ----------
    public async Task<Bill> SaveBillAsync(CartState c)
    {
        if (c.Lines.Count == 0) throw new InvalidOperationException("Add an item first.");
        await using var db = await f.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var ids = c.Lines.Select(l => l.ProductId).ToList();
        var prods = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        foreach (var l in c.Lines)
        {
            if (!prods.TryGetValue(l.ProductId, out var p)) throw new InvalidOperationException($"{l.Name} no longer exists.");
            if (p.Stock < l.Qty) throw new InvalidOperationException($"Only {p.Stock} of {p.Name} in stock.");
        }
        var t = c.Calc();
        decimal cash = c.Cash ?? 0, upi = c.Upi ?? 0, card = c.Card ?? 0;
        if (cash + upi + card == 0) cash = t.Total;                     // blank = full cash
        var paid = cash + upi + card;
        if (paid > t.Total)                                              // overpaid in cash = change returned
        {
            cash = Math.Max(0, cash - (paid - t.Total));
            if (cash + upi + card > t.Total) throw new InvalidOperationException("UPI and card payments exceed the total.");
        }
        var due = Math.Max(0, Math.Round(t.Total - (cash + upi + card), 2));
        var now = DateTime.Now; var day = now.Date;
        var n = await db.Bills.CountAsync(x => x.CreatedAt >= day) + 1;
        var bill = new Bill
        {
            No = $"INV-{now:yyyyMMdd}-{n:D4}", CreatedAt = now, Customer = c.Customer.Trim(),
            SubTotal = t.Sub, Discount = t.Disc, Taxable = t.Taxable, GstAmount = t.Gst, Total = t.Total,
            Cash = cash, Upi = upi, Card = card, Due = due,
            Lines = c.Lines.Select(l => new BillLine { ProductId = l.ProductId, Name = l.Name, Gst = l.Gst, Qty = l.Qty, Mrp = l.Mrp, Price = l.Price }).ToList()
        };
        foreach (var l in c.Lines) prods[l.ProductId].Stock -= l.Qty;
        db.Bills.Add(bill);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return bill;
    }

    public async Task HoldAsync(CartState c)
    {
        if (c.Lines.Count == 0) throw new InvalidOperationException("Add an item before holding.");
        await using var db = await f.CreateDbContextAsync();
        db.HeldBills.Add(new HeldBill
        {
            CreatedAt = DateTime.Now, Customer = c.Customer, Discount = c.Discount ?? 0,
            Items = c.Lines.Count, Total = c.Calc().Total, CartJson = JsonSerializer.Serialize(c.Lines)
        });
        await db.SaveChangesAsync();
    }

    public async Task<List<HeldBill>> HeldAsync()
    {
        await using var db = await f.CreateDbContextAsync();
        return (await db.HeldBills.ToListAsync()).OrderByDescending(h => h.CreatedAt).ToList();
    }

    public async Task ResumeAsync(int id, CartState c)
    {
        await using var db = await f.CreateDbContextAsync();
        var h = await db.HeldBills.FindAsync(id);
        if (h == null) return;
        c.Lines = JsonSerializer.Deserialize<List<CartLine>>(h.CartJson) ?? new();
        c.Customer = h.Customer; c.Discount = h.Discount == 0 ? null : h.Discount;
        db.HeldBills.Remove(h);
        await db.SaveChangesAsync();
    }

    public async Task DeleteHeldAsync(int id)
    {
        await using var db = await f.CreateDbContextAsync();
        await db.HeldBills.Where(h => h.Id == id).ExecuteDeleteAsync();
    }

    // ---------- purchases ----------
    public async Task SavePurchaseAsync(string supplier, string invoice, List<(int ProductId, int Qty, decimal Cost)> lines)
    {
        if (lines.Count == 0) throw new InvalidOperationException("Add at least one item.");
        await using var db = await f.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var ids = lines.Select(l => l.ProductId).ToList();
        var prods = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        var pb = new PurchaseBill { CreatedAt = DateTime.Now, Supplier = supplier.Trim(), InvoiceNo = invoice.Trim() };
        foreach (var (pid, qty, cost) in lines)
        {
            var p = prods[pid];
            p.Stock += qty;
            if (cost > 0) p.Cost = cost;
            pb.Lines.Add(new PurchaseLine { ProductId = pid, Qty = qty, Cost = cost });
        }
        pb.Total = pb.Lines.Sum(l => l.Qty * l.Cost);
        db.Purchases.Add(pb);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task<List<PurchaseBill>> RecentPurchasesAsync()
    {
        await using var db = await f.CreateDbContextAsync();
        return (await db.Purchases.ToListAsync()).OrderByDescending(p => p.CreatedAt).Take(5).ToList();
    }

    // ---------- bills and report ----------
    public async Task<List<Bill>> BillsAsync(string? q)
    {
        await using var db = await f.CreateDbContextAsync();
        var qry = db.Bills.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var like = $"%{q.Trim()}%";
            qry = qry.Where(b => EF.Functions.Like(b.No, like) || EF.Functions.Like(b.Customer, like));
        }
        return (await qry.ToListAsync()).OrderByDescending(b => b.CreatedAt).Take(200).ToList();
    }

    public async Task<Bill?> BillAsync(int id)
    {
        await using var db = await f.CreateDbContextAsync();
        return await db.Bills.Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == id);
    }

    public async Task<DayReport> ReportAsync(DateTime day)
    {
        await using var db = await f.CreateDbContextAsync();
        var s = day.Date; var e = s.AddDays(1);
        var bills = await db.Bills.Include(b => b.Lines).Where(b => b.CreatedAt >= s && b.CreatedAt < e).ToListAsync();
        var buys = await db.Purchases.Where(p => p.CreatedAt >= s && p.CreatedAt < e).ToListAsync();
        var r = new DayReport
        {
            Count = bills.Count, Sales = bills.Sum(b => b.Total), Gst = bills.Sum(b => b.GstAmount), Discount = bills.Sum(b => b.Discount),
            Cash = bills.Sum(b => b.Cash), Upi = bills.Sum(b => b.Upi), Card = bills.Sum(b => b.Card), Due = bills.Sum(b => b.Due),
            Purchases = buys.Sum(p => p.Total)
        };
        r.Top = bills.SelectMany(b => b.Lines).GroupBy(l => l.Name).Select(g => (g.Key, g.Sum(l => l.Qty)))
                     .OrderByDescending(x => x.Item2).Take(5).ToList();
        r.Low = (await db.Products.ToListAsync()).Where(p => p.Stock <= p.MinStock).OrderBy(p => p.Stock).ToList();
        return r;
    }
}
