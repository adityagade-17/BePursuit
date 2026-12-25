# Aditya Healthcare

A home-healthcare website with service pages, slot booking, enquiries, online payment, patient accounts and an admin dashboard.

**Built with:** ASP.NET Core Web API (.NET 10), Entity Framework Core, SQL Server, JWT, HTML, CSS, JavaScript and Bootstrap 5.3.

## Run it on your computer

You need:

- **Visual Studio 2026** with the *ASP.NET and web development* and *Data storage and processing* workloads. Visual Studio 2022 cannot target .NET 10.
- SQL Server LocalDB, which comes with the second workload.

Then:

1. Unzip the folder and open `AdityaHealthcare.sln`.
2. Right-click **AdityaHealthcare.Api** and choose **Set as Startup Project**.
3. Press **F5**. The first start downloads the packages, creates the database, and adds the services and example slots.
4. The site opens at `https://localhost:7180`. If asked, trust the development certificate.

| Page | Address | Log in with |
|---|---|---|
| Website | `/` | |
| Patient account | `/account` | Create an account on the site |
| Admin dashboard | `/admin` | `admin@example.com` / `Admin-local-2026` (development only) |

No email server is needed on your computer. Emails are saved as files in `src/AdityaHealthcare.Api/App_Data/mail`.

**To use full SQL Server instead of LocalDB**, change `ConnectionStrings:Default` in `appsettings.Development.json`, for example:
`Server=localhost;Database=AdityaHealthcare;Trusted_Connection=True;TrustServerCertificate=True`

## Where things are

```
AdityaHealthcare.sln
database/
  01_schema.sql              Creates every table (safe to run again)
  02_services.sql            Adds the starting services
src/
  AdityaHealthcare.Domain/          Entities and enums. Depends on nothing.
  AdityaHealthcare.Application/     Business rules, grouped by feature: Auth, Bookings, Catalog,
                                    Dashboard, Enquiries, Payments, Practitioners, Slots, Users
  AdityaHealthcare.Infrastructure/  EF Core, migrations, JWT, password hashing, email, Razorpay,
                                    and the worker that releases unpaid slots
  AdityaHealthcare.Api/
    Controllers/                    API endpoints
    Common/                         Error handling, security headers, policies
    Web/                            Builds the HTML pages, sitemap and robots.txt
    Pages/                          HTML pages, all placed inside _layout.html
    wwwroot/                        css, js, images, Bootstrap, icons and fonts
    AdityaHealthcare.http           Ready-made API requests to run in Visual Studio
```

Dependencies point inwards: Api -> Infrastructure -> Application -> Domain.

The pages are plain HTML. The server fills in titles and service text before sending them, because search engines read that HTML.

## Database

```
Users 1---* RefreshTokens, PasswordResetTokens
Users 1---* Bookings *---1 TimeSlots *---1 Services
                Bookings *---1 Services
                Bookings *---0..1 Practitioners *---* Services   (through PractitionerServices)
                Bookings 1---1 Payments
Enquiries *---0..1 Services
```

- Times are stored in UTC and shown in Indian time.
- A slot place is taken with one conditional `UPDATE`, so two people can never get the last place.
- Records with bookings cannot be deleted. They are hidden or turned off instead.

After you change an entity, open **Tools > NuGet Package Manager > Package Manager Console** and run:

```
Add-Migration DescribeYourChange -Project AdityaHealthcare.Infrastructure -StartupProject AdityaHealthcare.Api -OutputDir Persistence/Migrations
Script-Migration -Idempotent -Project AdityaHealthcare.Infrastructure -StartupProject AdityaHealthcare.Api
```

Install the package `Microsoft.EntityFrameworkCore.Tools` in AdityaHealthcare.Api once before the first use. The change is applied the next time you press F5.

## API

Errors always use the same JSON shape (ProblemDetails). Lists accept `page`, `pageSize` and usually `search`.

| Who | Method and path | Purpose |
|---|---|---|
| Anyone | `GET /api/settings`, `GET /api/services`, `GET /api/services/{slug}` | Public information |
| Anyone | `GET /api/services/{id}/slots` | Open times |
| Anyone | `POST /api/enquiries` | Send an enquiry |
| Anyone | `POST /api/auth/register`, `/login`, `/refresh`, `/logout`, `/forgot-password`, `/reset-password` | Accounts |
| Signed in | `GET, PUT /api/auth/me`, `POST /api/auth/change-password` | Own details |
| Signed in | `GET, POST /api/bookings`, `GET /api/bookings/{id}` | Own bookings |
| Signed in | `PUT /api/bookings/{id}/time`, `POST /api/bookings/{id}/cancel` | Move or cancel |
| Signed in | `POST /api/payments/order`, `POST /api/payments/verify` | Pay online |
| Razorpay | `POST /api/payments/webhook` | Payment notifications, checked by signature |
| Staff | `GET /api/admin/dashboard` | Overview |
| Staff | `GET /api/admin/bookings`, `GET /api/admin/bookings/{id}` | All bookings |
| Staff | `PUT /api/admin/bookings/{id}/status`, `/practitioner`, `/amount` | Manage a booking |
| Staff | `POST /api/admin/bookings/{id}/payment-received` | Record payment at the visit |
| Staff | `GET, PUT /api/admin/enquiries` | Handle enquiries |
| Staff | `GET, POST, PUT, DELETE /api/admin/slots` | Time slots |
| Staff | `GET /api/admin/services`, `GET /api/admin/practitioners` | Read lists |
| Admin | `POST, PUT, DELETE` on services and practitioners | Change lists |
| Admin | `GET, POST, PUT, DELETE /api/admin/users` | Users and roles |
| Admin | `POST /api/admin/bookings/{id}/refund`, `DELETE /api/admin/enquiries/{id}` | Refunds and removal |
| Monitoring | `GET /health` | Checks the database connection |

## Settings

Settings are in `appsettings.json`. On a live server, set them as environment variables, with two underscores between levels. **Never put live secrets in a file in source control.**

| Setting | Live value |
|---|---|
| `ConnectionStrings__Default` | Your SQL Server connection string |
| `Jwt__Key` | A random secret of 32 or more characters |
| `Site__BaseUrl` | `https://your-domain.com`, with no slash at the end |
| `Site__Name`, `Site__Phone`, `Site__WhatsApp`, `Site__Email`, `Site__Address`, `Site__Areas` | Business details. Empty ones are hidden on the site. |
| `AllowedHosts` | `your-domain.com;www.your-domain.com` |
| `Email__Host`, `Email__UserName`, `Email__Password`, `Email__From` | Your SMTP provider. Password resets need this. |
| `Razorpay__KeyId`, `Razorpay__KeySecret`, `Razorpay__WebhookSecret` | From the Razorpay dashboard |
| `Database__AdminEmail`, `Database__AdminPassword` | Creates the first admin. Remove both after the first login. |
| `Booking__ChangeCutoffHours`, `Booking__MinimumNoticeMinutes`, `Booking__PaymentWindowMinutes` | Booking rules |

To make a secret in PowerShell:

```
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
```

### Online payment

The site offers only "Pay at the visit" until the Razorpay keys are set. To turn on online payment:

1. Create a Razorpay account and get **test** keys.
2. On your computer, right-click AdityaHealthcare.Api, choose **Manage User Secrets**, and add:
   `{ "Razorpay": { "KeyId": "...", "KeySecret": "..." } }`
3. In the Razorpay dashboard, turn on **automatic capture**. Payments that are not captured are returned to the customer.
4. On the live site, add a webhook to `https://your-domain.com/api/payments/webhook` for `payment.captured` and `order.paid`, and set the same secret in `Razorpay__WebhookSecret`.
5. Make a test payment, a cancellation and a refund before switching to live keys.

## Put it online

**1. Database.** Create an empty SQL Server database. Run `01_schema.sql`, then `02_services.sql`. With `sqlcmd`, add `-I -f 65001`.

**2. Publish.** In Visual Studio, right-click **AdityaHealthcare.Api** and choose **Publish**. Or run:

```
dotnet publish src/AdityaHealthcare.Api -c Release -o publish
```

**3. Host.** Choose one:

- **Azure App Service:** create a Web App with the .NET 10 runtime and an Azure SQL database, publish from Visual Studio, and add the settings under *Environment variables*. Also add `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` and turn on *Always On*, so unpaid slots are released on time.
- **Windows Server with IIS:** install the .NET 10 Hosting Bundle, copy the `publish` folder, create a site with an application pool set to *No Managed Code*, and add the settings as environment variables. Set the application pool's start mode to *AlwaysRunning*.
- **Linux behind Nginx:** run `dotnet AdityaHealthcare.Api.dll` as a service, forward HTTPS traffic to it, and set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`.

**4. Check.** Open `/health`, log in to `/admin`, add real practitioners and slots, and make one booking.

## Before real patients use it

- Replace the example services, prices and contact details.
- Ask a lawyer to review the privacy, terms and refund pages. They are first drafts, and the site stores personal and health-related information covered by India's DPDP Act.
- Set up daily database backups and test restoring one.
- Turn on HTTPS and test a real phone, a real email and a full payment.

## Security built in

Hashed passwords (PBKDF2), short JWT sessions with a protected refresh cookie, account lockout, request limits, role checks on the server, a content security policy, signature checks on payments, and encoded output everywhere.
