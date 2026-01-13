using PMSAI.WEB.Services;

var builder = WebApplication.CreateBuilder(args);

// ==============================
// SERVICES (ALWAYS BEFORE BUILD)
// ==============================

// MVC
builder.Services.AddControllersWithViews();

// DB & AI Services
builder.Services.AddScoped<DatabaseService>();
builder.Services.AddScoped<IPMSAIService, PMSAIService>();

// 🔥 SESSION + CONTEXT (NO LOGIN REQUIRED)
builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddHttpContextAccessor();

// ==============================
// BUILD APP
// ==============================
var app = builder.Build();

// ==============================
// MIDDLEWARE PIPELINE
// ==============================

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// 🔥 SESSION MUST BE BEFORE AUTHORIZATION
app.UseSession();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// ==============================
// STARTUP DB CHECK (OPTIONAL)
// ==============================
try
{
    using var scope = app.Services.CreateScope();
    var dbService = scope.ServiceProvider.GetRequiredService<DatabaseService>();
    var isConnected = await dbService.TestConnectionAsync();
    Console.WriteLine($"Database Connection: {(isConnected ? "SUCCESS" : "FAILED")}");
}
catch (Exception ex)
{
    Console.WriteLine($"Startup Error: {ex.Message}");
}

app.Run();
