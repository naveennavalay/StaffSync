using System;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    [Authorize(Roles = "Global Administrator")]
    public sealed class EmployeeEducationController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<EmployeeEducationController> _logger;

        public EmployeeEducationController(IConfiguration configuration, IHttpClientFactory httpClientFactory,
            ILogger<EmployeeEducationController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> EmployeeEducation(string? client, int employeeId, CancellationToken cancellationToken)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect)) return NotFound();
            if (redirect) return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey)) return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });
            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Get, $"api/employee-education/{adminEmployeeId}/{employeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult { StatusCode = (int)response.StatusCode, ContentType = "application/json; charset=utf-8", Content = string.IsNullOrWhiteSpace(body) ? "{}" : body };
            }
            catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
            {
                _logger.LogError(ex, "Unable to retrieve education master list for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new { success = false, message = "Education information is currently unavailable." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEmployeeEducation(string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect)) return NotFound();
            if (redirect) return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();
            if (input.ValueKind != JsonValueKind.Object || !input.TryGetProperty("employeeId", out var id) || !id.TryGetInt32(out int employeeId) || employeeId <= 0)
                return BadRequest(new { success = false, message = "A valid employee is required." });
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey)) return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });
            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Post, $"api/employee-education/save/{adminEmployeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(input.GetRawText(), Encoding.UTF8, "application/json");
                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult { StatusCode = (int)response.StatusCode, ContentType = "application/json; charset=utf-8", Content = string.IsNullOrWhiteSpace(body) ? "{}" : body };
            }
            catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
            {
                _logger.LogError(ex, "Unable to save education information for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new { success = false, message = "Education information could not be saved because the profile service is unavailable." });
            }
        }
    }
}
