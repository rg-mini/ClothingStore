# ClothingStore

A full-featured clothing e-commerce web application built with ASP.NET Core MVC (.NET 9), Entity Framework Core and SQL Server. It has a customer storefront and an admin area.

## Features

**Storefront**
- Product browsing with search, infinite scroll and multi-select filters (audience, category, fabric, pattern, style, fit)
- Category tree with sub-categories, plus a "Shop by gender / category / attribute" menu
- Size and color variants with live stock availability
- Cart, wishlist and quick-add popup (AJAX, no page reload)
- Checkout with Cash on Delivery (online payment code included, see Status)
- Similar-items recommendations (weighted scoring)
- Sale campaigns with automatic discount pricing
- Profile page: edit details and change password
- Responsive, mobile-friendly layout

**Admin**
- Products with multiple images (set the main image, assign images to colors)
- Variant generator (size x color) with per-variant stock and SKU
- Master data: sizes, colors, fabrics, patterns, fits, styles
- Categories (parent/child), orders, sale campaigns
- Homepage settings (banners, templates, brand logo)

## Tech stack

| Area | Technology |
|---|---|
| Framework | ASP.NET Core MVC, .NET 9, Razor |
| Data | Entity Framework Core (Code First), SQL Server |
| Auth | ASP.NET Core Identity (roles: Admin, Customer) |
| Front end | Bootstrap 5, Bootstrap Icons, vanilla JavaScript |
| Email | MailKit (Gmail SMTP) |

## Getting started

### Prerequisites
- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- SQL Server or SQL Server Express
- Visual Studio 2022 (or the `dotnet` CLI)

### 1. Clone
```bash
git clone https://github.com/[yourname]/ClothingStore.git
cd ClothingStore
```

### 2. Database connection
Edit `ConnectionStrings:DefaultConnection` in `appsettings.json` to match your SQL Server instance.

### 3. Secrets (never commit these)
Run from the project folder (the one with the `.csproj`):



### 4. Create the database
In Visual Studio, open the Package Manager Console and run:

or with the CLI: `dotnet ef database update`

### 5. Run
Press F5 in Visual Studio, or run `dotnet run`. Log in with the admin email and password from step 3.

### 6. Add some data
Sign in as admin, then:
1. Add sizes, colors and fabrics under the admin menu
2. Create categories, then products
3. Open a product's Variants page, tick sizes and colors, click Generate, and set stock

Uploaded images are stored in `wwwroot/images/` and are not part of the repository.

## Project structure

```
Areas/Admin/      Admin controllers and views
Controllers/      Storefront controllers
Models/           Entities and enums
ViewModels/       Form and page models
Services/         Pricing, cart rules, pagination, recommendations, email, payments
ViewComponents/   Reusable components (brand logo)
Views/            Razor views and partials
wwwroot/          CSS, JavaScript, images
Migrations/       EF Core migrations
```

## Design decisions
- **Variants:** one `ProductVariant` table with nullable size and color keys supports size and color, size only, color only, or no variants.
- **Audience vs category:** categories describe the item (Jeans), and a separate `TargetAudience` says who it is for, so there are no duplicate Men's/Women's categories.
- **Orders keep a snapshot** of name, size, color and price, so later edits never change history.
- **Stock safety:** checkout uses an atomic `UPDATE ... WHERE Stock >= qty` inside a transaction to prevent overselling.
- **Passwords** are stored as salted hashes by ASP.NET Core Identity and cannot be read back.

## Status and known limitations
- Cash on Delivery works end to end.
- Online payment (Razorpay) is implemented but has not been tested against gateway keys.
- Cancelling an order as admin does not yet return stock.
- Account lockout and email confirmation are not enabled yet.
- There are no automated tests yet.

## Screenshots
<img width="940" height="438" alt="Screenshot 2026-12-04 225838" src="https://github.com/user-attachments/assets/322dde04-3eb1-4cdb-a73b-85f876d61ccb" />
<img width="162" height="371" alt="Screenshot 2026-12-04 225905" src="https://github.com/user-attachments/assets/4d15023f-133e-49c7-82f3-79a2bcf36844" />
<img width="164" height="373" alt="image" src="https://github.com/user-attachments/assets/906cbb28-95a6-4444-bcea-375807bd5ecb" />
<img width="162" height="372" alt="image" src="https://github.com/user-attachments/assets/2a5899b4-cab0-484e-8894-46fffae71a89" />

<img width="932" height="443" alt="image" src="https://github.com/user-attachments/assets/25fb3606-c9a0-4cb9-8ae0-e2e57320f5d9" />


