using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    [Authorize]
    public class MyAssetsController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<MyAssetsController> _logger;

        public MyAssetsController(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<MyAssetsController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Index(string? client)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, "Tenant configuration is missing or invalid.");

            if (!TenantRouteHelper.TryResolve(
                client, _configuration, out var clientSlug, out var redirect))
                return NotFound();

            if (redirect)
                return RedirectToAction(nameof(Index), new { client = clientSlug });

            ViewBag.ClientSlug = clientSlug;
            ViewBag.EmployeeName = User.Identity?.Name ?? "Employee";
            return View();
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> DashboardData(
            string? client, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new
                {
                    success = false,
                    message = "Tenant configuration is missing or invalid."
                });

            if (!TenantRouteHelper.TryResolve(
                client, _configuration, out var clientSlug, out var redirect))
                return NotFound(new { success = false, message = "Invalid client route." });

            if (redirect)
                return RedirectToAction(nameof(DashboardData), new { client = clientSlug });

            // Never accept an employee ID from the browser.
            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new
                {
                    success = false,
                    message = "IntegrationService:ProfileApiKey is not configured."
                });

            try
            {
                var integrationClient = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Get, $"api/employee-assets/{employeeId}");

                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Headers.CacheControl =
                    new System.Net.Http.Headers.CacheControlHeaderValue
                    {
                        NoCache = true,
                        NoStore = true
                    };

                using var response = await integrationClient.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                if (string.IsNullOrWhiteSpace(body))
                    body = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        success = false,
                        message = "Asset service returned an empty response."
                    });

                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to load assets for employee {EmployeeId}.", employeeId);

                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Asset service is currently unavailable."
                });
            }
        }
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> PendingRequests(
            string? client, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });

            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect))
                return NotFound(new { success = false, message = "Invalid client route." });

            if (redirect)
                return RedirectToAction(nameof(PendingRequests), new { client = clientSlug });

            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var integrationClient = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Get,
                    $"api/employee-assets/pending/{employeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue
                {
                    NoCache = true, NoStore = true
                };

                using var response = await integrationClient.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body)
                        ? "{\"success\":false,\"message\":\"Asset service returned an empty response.\"}"
                        : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to load pending asset requests for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Asset service is currently unavailable." });
            }
        }

    }
}
