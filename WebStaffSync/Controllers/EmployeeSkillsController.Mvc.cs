using System;
using System.Net;
using System.Net.Http;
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
    public sealed class EmployeeSkillsController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<EmployeeSkillsController> _logger;

        public EmployeeSkillsController(IConfiguration configuration, IHttpClientFactory httpClientFactory,
            ILogger<EmployeeSkillsController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> EmployeeSkills(string? client, int employeeId, CancellationToken cancellationToken)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect)) return NotFound();
            if (redirect) return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int adminEmployeeId) || adminEmployeeId <= 0) return Challenge();
            return await Forward(HttpMethod.Get, $"api/employee-skills/{adminEmployeeId}/{employeeId}", null, cancellationToken);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEmployeeSkills(string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect)) return NotFound();
            if (redirect) return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int adminEmployeeId) || adminEmployeeId <= 0) return Challenge();
            if (input.ValueKind != JsonValueKind.Object || !input.TryGetProperty("employeeId", out var id) || !id.TryGetInt32(out int employeeId) || employeeId <= 0)
                return BadRequest(new { success = false, message = "A valid employee is required." });
            return await Forward(HttpMethod.Post, $"api/employee-skills/save/{adminEmployeeId}", input.GetRawText(), cancellationToken);
        }

        private async Task<IActionResult> Forward(HttpMethod method, string path, string body, CancellationToken cancellationToken)
        {
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey)) return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });
            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(method, path);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                if (body != null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult { StatusCode = (int)response.StatusCode, ContentType = "application/json; charset=utf-8", Content = string.IsNullOrWhiteSpace(responseBody) ? "{}" : responseBody };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Employee skills request failed.");
                return StatusCode((int)HttpStatusCode.BadGateway, new { success = false, message = "Employee skills service is currently unavailable." });
            }
        }
    }
}
