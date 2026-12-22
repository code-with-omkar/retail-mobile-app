using QuickCommerce.Infrastructure.Documents;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using QuickCommerce.Api.Hosting;
using QuickCommerce.Api.Security;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;

namespace QuickCommerce.Api.Extensions;

public static class ApiServiceCollectionExtensions
{
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddControllers();
        var delivery = configuration.GetSection(DeliverySettings.SectionName).Get<DeliverySettings>() ?? new DeliverySettings();
        delivery.Validate();
        services.AddSingleton(delivery);
        services.AddSingleton<IDeliveryEstimator, DeliveryEstimator>();
        var pricing = configuration.GetSection(PricingSettings.SectionName).Get<PricingSettings>()
            ?? throw new InvalidOperationException("The Pricing section (DeliveryFee, HandlingFee, FreeDeliveryThreshold) must be configured.");
        pricing.Validate();
        services.AddSingleton(pricing);
        var payments = configuration.GetSection(PaymentSettings.SectionName).Get<PaymentSettings>() ?? new PaymentSettings();
        payments.Validate();
        services.AddSingleton(payments);
        if (payments.Enabled)
        {
            services.AddHttpClient<IPaymentGateway, QuickCommerce.Infrastructure.Payments.RazorpayGateway>();
            services.AddHostedService<QuickCommerce.Api.Hosting.PaymentBackgroundService>();
        }
        else
        {
            services.AddSingleton<IPaymentGateway, QuickCommerce.Infrastructure.Payments.DisabledPaymentGateway>();
        }

        var addresses = configuration.GetSection(AddressSettings.SectionName).Get<AddressSettings>() ?? new AddressSettings();
        addresses.Validate();
        services.AddSingleton(addresses);
        var account = configuration.GetSection(AccountSettings.SectionName).Get<AccountSettings>() ?? new AccountSettings();
        account.Validate();
        services.AddSingleton(account);
        services.AddSingleton(configuration.GetSection(RegistrationSettings.SectionName).Get<RegistrationSettings>() ?? new RegistrationSettings());
        var email = configuration.GetSection(EmailSettings.SectionName).Get<EmailSettings>() ?? new EmailSettings();
        if (!environment.IsDevelopment())
        {
            email.ValidateForNonDevelopment();
        }

        services.AddSingleton(email);
        var onboarding = configuration.GetSection(StoreOnboardingSettings.SectionName).Get<StoreOnboardingSettings>() ?? new StoreOnboardingSettings();
        onboarding.Validate();
        services.AddSingleton(onboarding);
        var sms = configuration.GetSection(SmsSettings.SectionName).Get<SmsSettings>() ?? new SmsSettings();
        if (!environment.IsDevelopment())
        {
            sms.ValidateForNonDevelopment();
        }

        services.AddSingleton(sms);
        var documents = configuration.GetSection(DocumentStorageSettings.SectionName).Get<DocumentStorageSettings>() ?? new DocumentStorageSettings();
        if (string.IsNullOrWhiteSpace(documents.RootPath))
        {
            documents.RootPath = environment.IsDevelopment()
                ? Path.Combine(environment.ContentRootPath, "App_Data", "store-documents")
                : throw new InvalidOperationException("DocumentStorage:RootPath must be configured outside Development (a persistent folder shared by all instances, outside the web root).");
        }

        services.AddSingleton(documents);
        services.AddAuthRateLimiting(configuration);
        services.AddTrustedProxies(configuration);
        ValidateProductionConfiguration(configuration, environment);
        services.AddHealthChecks();
        services.AddHostedService<ShutdownLoggingHostedService>();
        services.AddOpenApi();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options => ConfigureJwt(options, configuration, environment));
        services.AddAuthorization(options =>
        {
            options.AddPolicy(SecurityPolicies.Orders, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context =>
                    context.User.IsInRole("Customer") ||
                    context.User.IsInRole("StoreStaff") ||
                    context.User.IsInRole("Admin") ||
                    context.User.IsInRole("ApplicationAdmin") ||
                    context.User.Claims.Any(claim => claim.Type == "permission" && claim.Value == "orders:read")));
            options.AddPolicy(SecurityPolicies.StoreOrderOperations, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context =>
                    context.User.IsInRole("StoreStaff") ||
                    context.User.IsInRole("Admin") ||
                    context.User.Claims.Any(claim => claim.Type == "permission" && claim.Value == "orders:operate")));
            options.AddPolicy(SecurityPolicies.AdminManagement, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context =>
                    context.User.IsInRole("Admin") ||
                    context.User.IsInRole("ApplicationAdmin") ||
                    context.User.Claims.Any(claim => claim.Type == "permission" && claim.Value == "users:manage") ||
                    context.User.Claims.Any(claim => claim.Type == "permission" && claim.Value == "roles:manage") ||
                    context.User.Claims.Any(claim => claim.Type == "permission" && claim.Value == "permissions:manage")));
            options.AddPolicy(SecurityPolicies.AdminDataRead, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context =>
                    context.User.IsInRole("ApplicationAdmin") ||
                    context.User.IsInRole("Admin") ||
                    context.User.IsInRole("StoreStaff") ||
                    context.User.Claims.Any(claim => claim.Type == "permission" && claim.Value == "Store.Read")));
        });
        services.AddSwaggerGen(options =>
        {
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Enter a JWT bearer token."
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = []
            });
        });
        services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
        return services;
    }

    private static void ConfigureJwt(JwtBearerOptions options, IConfiguration configuration, IHostEnvironment environment)
    {
        var issuer = configuration["Jwt:Issuer"];
        var audience = configuration["Jwt:Audience"];
        var signingKey = configuration["Jwt:SigningKey"];
        if (!environment.IsDevelopment() && string.IsNullOrWhiteSpace(signingKey))
        {
            throw new InvalidOperationException("Jwt:SigningKey must be configured outside Development.");
        }

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = !string.IsNullOrWhiteSpace(issuer),
            ValidIssuer = issuer,
            ValidateAudience = !string.IsNullOrWhiteSpace(audience),
            ValidAudience = audience,
            ValidateIssuerSigningKey = !string.IsNullOrWhiteSpace(signingKey),
            IssuerSigningKey = string.IsNullOrWhiteSpace(signingKey) ? null : new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    }

    private static void ValidateProductionConfiguration(IConfiguration configuration, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            return;
        }

        var requiredSettings = new[]
        {
            "Jwt:Issuer",
            "Jwt:Audience",
            "Jwt:SigningKey",
            "ConnectionStrings:QuickCommerceDb"
        };
        var missingSettings = requiredSettings.Where(setting => string.IsNullOrWhiteSpace(configuration[setting])).ToArray();
        if (missingSettings.Length > 0)
        {
            throw new InvalidOperationException($"Required production settings are missing: {string.Join(", ", missingSettings)}");
        }
    }
}
