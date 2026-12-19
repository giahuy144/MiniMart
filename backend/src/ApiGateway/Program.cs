using System.Security.Claims;
using ApiGateway.Middlewares;
using MiniMart.Shared.Security;
using Ocelot.Authorization;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Load Ocelot routing configuration (supports ocelot.Docker.json when ASPNETCORE_ENVIRONMENT=Docker)
builder.Configuration
    .AddJsonFile("ocelot.json", optional: false, reloadOnChange: true)
    .AddJsonFile($"ocelot.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true);

// Configure CORS for Angular Frontend
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(
                  "http://localhost:4200", "http://127.0.0.1:4200",
                  "http://localhost:3000", "http://127.0.0.1:3000",
                  "http://localhost:5173", "http://127.0.0.1:5173")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .WithExposedHeaders("Content-Disposition")
              .AllowCredentials();
    });
});

// Configure JWT Bearer Authentication (shared JwtSettings with AuthService)
builder.Services.AddCustomJwtAuthentication(builder.Configuration);

// Register Ocelot
builder.Services.AddOcelot(builder.Configuration);

var app = builder.Build();

app.UseCors("AllowFrontend");

// Global error & gateway status-code middleware (401, 403, 502, 500 -> ApiResponse)
app.UseMiddleware<GatewayErrorHandlingMiddleware>();

app.UseAuthentication();
app.UseAuthorization();

// Xóa header X-Internal-Key từ client bên ngoài để tránh giả mạo gọi nội bộ qua Gateway
app.Use(async (context, next) =>
{
    context.Request.Headers.Remove(InternalOrRolesAttribute.HeaderName);
    await next();
});

var pipelineConfig = new OcelotPipelineConfiguration
{
    AuthorizationMiddleware = async (context, next) =>
    {
        var downstreamRoute = context.Items.DownstreamRoute();
#pragma warning disable CS0618
        var isAuthenticatedRoute = (downstreamRoute?.AuthenticationOptions?.AuthenticationProviderKeys?.Any() ?? false)
            || !string.IsNullOrEmpty(downstreamRoute?.AuthenticationOptions?.AuthenticationProviderKey);
#pragma warning restore CS0618

        if (isAuthenticatedRoute && context.User.Identity?.IsAuthenticated != true)
        {
            context.Items.SetError(new UnauthenticatedError("Unauthorized"));
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        // Enforce comma-separated role requirements from RouteClaimsRequirement
        if (downstreamRoute?.RouteClaimsRequirement is { Count: > 0 } requirements)
        {
            foreach (var (claimKey, allowedValuesRaw) in requirements)
            {
                var allowedValues = allowedValuesRaw
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                var userClaimValues = context.User.Claims
                    .Where(c => string.Equals(c.Type, claimKey, StringComparison.OrdinalIgnoreCase)
                             || (claimKey == "Role" && c.Type == ClaimTypes.Role)
                             || (claimKey == ClaimTypes.Role && c.Type == "role"))
                    .Select(c => c.Value)
                    .ToList();

                if (!userClaimValues.Any(v => allowedValues.Contains(v, StringComparer.OrdinalIgnoreCase)))
                {
                    context.Items.SetError(new UnauthorizedError("Forbidden"));
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }
            }
        }

        // Forward UserId and Role claims to downstream services (Authorization header is preserved by Ocelot)
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? context.User.FindFirstValue("sub");
            var role = context.User.FindFirstValue(ClaimTypes.Role)
                    ?? context.User.FindFirstValue("role");

            if (!string.IsNullOrEmpty(userId))
            {
                context.Request.Headers["X-User-Id"] = userId;
            }

            if (!string.IsNullOrEmpty(role))
            {
                context.Request.Headers["X-User-Role"] = role;
            }
        }

        await next.Invoke();
    }
};

await app.UseOcelot(pipelineConfig);

app.Run();
