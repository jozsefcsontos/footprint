using Shop.Business.Interfaces;
using Shop.Business.Managers;
using Shop.Business.Services;
using Shop.Data;
using Shop.Data.Repositories;
using Shop.Web.Jobs;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSingleton<ShopStore>();
builder.Services.AddSingleton<IProductRepository, ProductRepository>();
builder.Services.AddSingleton<IOrderRepository, OrderRepository>();
builder.Services.AddSingleton<ICustomerRepository, CustomerRepository>();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IAuditLog, AuditLog>();
builder.Services.AddSingleton<IEmailSender, ConsoleEmailSender>();
builder.Services.AddSingleton<INotificationService, NotificationService>();
builder.Services.AddSingleton<IPricingService, PricingService>();
builder.Services.AddSingleton<IDiscountService, DiscountService>();
builder.Services.AddSingleton<IInventoryService, InventoryService>();
builder.Services.AddSingleton<IShippingCalculator, ShippingCalculator>();
builder.Services.AddSingleton<IProductManager, ProductManager>();
builder.Services.AddSingleton<IOrderManager, OrderManager>();
builder.Services.AddSingleton<ICustomerManager, CustomerManager>();
builder.Services.AddHostedService<AbandonedOrdersJob>();

var app = builder.Build();
app.MapControllers();
app.Run();
