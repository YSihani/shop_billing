# Counter: shopkeeper billing and stock (Blazor, .NET 8)

Run:  dotnet run   (then open the https://localhost URL it prints)

- One Blazor Web App (interactive server), EF Core, SQLite file `shop.db` created on first run with 5 sample products.
- No admin module or login: every screen is open to whoever uses the shop terminal.
- Camera scan needs HTTPS or localhost and a browser with BarcodeDetector (Chrome/Edge). USB/Bluetooth scanners type into the search box and work everywhere.
- SQL Server: add Microsoft.EntityFrameworkCore.SqlServer, swap UseSqlite for UseSqlServer in Program.cs, and replace EnsureCreated with migrations.
