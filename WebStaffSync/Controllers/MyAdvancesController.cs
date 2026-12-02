using System.Net;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    [Authorize]
    public class MyAdvancesController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<MyAdvancesController> _logger;

        public MyAdvancesController(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<MyAdvancesController> logger)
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
                return StatusCode(500,
                    "Tenant:ClientSlug is missing or invalid in WebStaffSync configuration.");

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
                return StatusCode(500, "Tenant configuration is missing or invalid.");

            if (!TenantRouteHelper.TryResolve(
                client, _configuration, out var clientSlug, out var redirect))
                return NotFound();

            if (redirect)
                return RedirectToAction(nameof(DashboardData), new { client = clientSlug });

            // Never accept employee ID from the browser.
            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var endpoint = $"api/employee-advances/{employeeId}";
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];

            if (string.IsNullOrWhiteSpace(endpoint))
                return StatusCode(500, "IntegrationService:MyAdvancesEndpoint is not configured.");

            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, "IntegrationService:ProfileApiKey is not configured.");

            try
            {
                var integrationClient = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);

                using var response = await integrationClient.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to load advances for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Advance service is currently unavailable."
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> SubmitAdvanceRequest(
            [FromBody] AdvanceRequestSubmitModel model,
            string? client,
            CancellationToken cancellationToken)
        {
            if (model == null || model.AdvanceTypeID <= 0 || model.Tenure <= 0 ||
                model.AdvanceAmount <= 0 || string.IsNullOrWhiteSpace(model.StartDate) ||
                string.IsNullOrWhiteSpace(model.Reason))
                return BadRequest(new { success = false, message = "Please provide all required advance request details." });

            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });

            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect))
                return NotFound(new { success = false, message = "The requested client could not be resolved." });

            if (redirect)
                return BadRequest(new { success = false, message = "Please reload the page using the correct client address before submitting." });

            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out var employeeId) || employeeId <= 0)
                return Unauthorized(new { success = false, message = "Your employee login could not be verified. Please sign in again." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var integrationClient = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Post, "api/employee-advances/request/" + employeeId);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(
                    System.Text.Json.JsonSerializer.Serialize(model),
                    Encoding.UTF8,
                    "application/json");

                using var response = await integrationClient.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (string.IsNullOrWhiteSpace(body))
                    body = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        success = false,
                        message = "IntegrationService returned an empty response (HTTP " + (int)response.StatusCode + ")."
                    });

                if (!response.IsSuccessStatusCode)
                    _logger.LogWarning(
                        "Advance request submission returned HTTP {StatusCode} for employee {EmployeeId}. Body: {Body}",
                        (int)response.StatusCode, employeeId, body);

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
                _logger.LogError(ex, "Unable to submit advance request for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Advance request service is currently unavailable."
                });
            }
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> PendingRequests(
            string? client, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, "Tenant configuration is missing or invalid.");

            if (!TenantRouteHelper.TryResolve(
                client, _configuration, out var clientSlug, out var redirect))
                return NotFound();

            if (redirect)
                return RedirectToAction(nameof(PendingRequests), new { client = clientSlug });

            // Employee identity comes only from the authenticated session.
            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, "IntegrationService:ProfileApiKey is not configured.");

            try
            {
                var integrationClient = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Get, $"api/employee-advances/pending-requests/{employeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);

                using var response = await integrationClient.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to load pending advance requests for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Pending advance request service is currently unavailable."
                });
            }
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> AdvanceTypes(string? client, CancellationToken cancellationToken)
        {
            return ProxyAdvanceService("api/employee-advances/types/", client, cancellationToken);
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> AdvanceEligibility(int advanceTypeId, string? client, CancellationToken cancellationToken)
        {
            if (advanceTypeId <= 0) return Task.FromResult<IActionResult>(BadRequest("A valid advance type is required."));
            return ProxyAdvanceService("api/employee-advances/eligibility/", client, cancellationToken, advanceTypeId);
        }

        private async Task<IActionResult> ProxyAdvanceService(
            string routePrefix, string? client, CancellationToken cancellationToken, int advanceTypeId = 0)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, "Tenant configuration is missing or invalid.");
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect))
                return NotFound();
            if (redirect)
            {
                if (advanceTypeId > 0)
                    return RedirectToAction(nameof(AdvanceEligibility), new { client = clientSlug, advanceTypeId = advanceTypeId });
                return RedirectToAction(nameof(AdvanceTypes), new { client = clientSlug });
            }

            // Employee identity is always taken from the authenticated cookie.
            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, "IntegrationService:ProfileApiKey is not configured.");

            string endpoint = routePrefix + employeeId;
            if (advanceTypeId > 0) endpoint += "/" + advanceTypeId;
            try
            {
                var integrationClient = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                using var response = await integrationClient.SendAsync(request,
                    HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to retrieve advance setup for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Advance service is currently unavailable." });
            }
        }

    }

    public class AdvanceRequestSubmitModel
    {
        public int AdvanceTypeID { get; set; }
        public decimal Tenure { get; set; }
        public decimal AdvanceAmount { get; set; }
        public string StartDate { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
    }
}
