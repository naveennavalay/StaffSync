using System;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    /// <summary>
    /// Same-origin, tenant-validated proxy for Professional Information Save.
    /// The administrator identity is taken from the authenticated claim, never from the browser.
    /// </summary>
    [Authorize(Roles = "Global Administrator")]
    public sealed class EmployeeProfessionalInformationController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<EmployeeProfessionalInformationController> _logger;

        public EmployeeProfessionalInformationController(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<EmployeeProfessionalInformationController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> Save(string? client, [FromBody] JsonElement payload, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect) || redirect)
                return NotFound(new { success = false, message = "The tenant route is invalid. Please reload the page." });

            if (payload.ValueKind != JsonValueKind.Object ||
                !payload.TryGetProperty("employeeId", out var employeeIdValue) ||
                !employeeIdValue.TryGetInt32(out int employeeId) || employeeId <= 0)
                return BadRequest(new { success = false, message = "A valid employee is required." });

            var adminText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(adminText, out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    $"api/employee-professional-information/save/{adminEmployeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(payload.GetRawText(), System.Text.Encoding.UTF8, "application/json");

                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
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
                _logger.LogError(ex, "Professional Information save proxy failed for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Professional Information service is currently unavailable. Please try again." });
            }
        }
    }
}
