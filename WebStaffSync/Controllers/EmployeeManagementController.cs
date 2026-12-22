using System;
using System.Net;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    [Authorize(Roles = "Global Administrator")]
    public sealed class EmployeeManagementController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<EmployeeManagementController> _logger;

        public EmployeeManagementController(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<EmployeeManagementController> logger)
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

            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect))
                return NotFound();

            if (redirect)
                return RedirectToAction(nameof(Index), new { client = clientSlug });

            ViewBag.ClientSlug = clientSlug;
            ViewBag.EmployeeName = User.Identity?.Name ?? "Employee";
            return View();
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> ActiveEmployees(string? client, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });

            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();

            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out int employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"api/employee-management/active-employees/{employeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue
                {
                    NoCache = true,
                    NoStore = true
                };

                using var response = await api.SendAsync(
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
                    "Unable to retrieve active employees for Global Administrator employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Employee information is currently unavailable. Please try again."
                });
            }
        }
    }
}
