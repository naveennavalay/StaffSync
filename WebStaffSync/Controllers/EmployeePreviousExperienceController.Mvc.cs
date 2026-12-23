using System;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    // Add this controller as a separate file; it deliberately leaves the existing
    // EmployeeManagementController untouched.
    public sealed class EmployeePreviousExperienceController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmployeePreviousExperienceController> _logger;

        public EmployeePreviousExperienceController(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ILogger<EmployeePreviousExperienceController> logger)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> PreviousExperienceCompanies(
            string? client, CancellationToken cancellationToken)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();
            if (redirect) return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "Profile API key is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Get, "api/employee-previous-experience/companies");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                using var response = await api.SendAsync(request, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult { StatusCode = (int)response.StatusCode, ContentType = "application/json; charset=utf-8", Content = string.IsNullOrWhiteSpace(body) ? "{}" : body };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to retrieve previous-experience company list.");
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Company information is currently unavailable." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePreviousExperience(
            string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();
            if (redirect) return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();

            if (input.ValueKind != JsonValueKind.Object ||
                !input.TryGetProperty("employeeId", out var empElement) ||
                !empElement.TryGetInt32(out int employeeId) || employeeId <= 0)
                return BadRequest(new { success = false, message = "A valid employee is required." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "Profile API key is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Post,
                    $"api/employee-previous-experience/save/{adminEmployeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(input.GetRawText(), Encoding.UTF8, "application/json");
                using var response = await api.SendAsync(request, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult { StatusCode = (int)response.StatusCode, ContentType = "application/json; charset=utf-8", Content = string.IsNullOrWhiteSpace(body) ? "{}" : body };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to save previous experience for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Previous experience could not be saved because the profile service is unavailable." });
            }
        }
    }
}
