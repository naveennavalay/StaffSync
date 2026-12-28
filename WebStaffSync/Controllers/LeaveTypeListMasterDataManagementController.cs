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
    public sealed class LeaveTypeListMasterDataManagementController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<LeaveTypeListMasterDataManagementController> _logger;

        public LeaveTypeListMasterDataManagementController(IConfiguration configuration,
            IHttpClientFactory httpClientFactory, ILogger<LeaveTypeListMasterDataManagementController> logger)
        { _configuration = configuration; _httpClientFactory = httpClientFactory; _logger = logger; }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult LeaveTypeList(string? client)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect)) return NotFound();
            if (redirect) return RedirectToAction(nameof(LeaveTypeList), new { client = slug });
            ViewBag.ClientSlug = slug;
            ViewBag.EmployeeName = User.Identity?.Name ?? "Employee";
            return View("~/Views/MasterDataManagement/LeaveTypeList.cshtml");
        }

        [HttpGet, ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> LeaveTypeListData(string? client, CancellationToken cancellationToken)
            => ForwardAsync(HttpMethod.Get, "list", null, client, cancellationToken);

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> CreateLeaveType(string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
            => ForwardAsync(HttpMethod.Post, "create", input, client, cancellationToken);

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> UpdateLeaveType(string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
            => ForwardAsync(HttpMethod.Post, "update", input, client, cancellationToken);

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> UpdateLeaveTypeStatus(string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
            => ForwardAsync(HttpMethod.Post, "status", input, client, cancellationToken);

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> DeleteLeaveType(string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
            => ForwardAsync(HttpMethod.Post, "delete", input, client, cancellationToken);

        private async Task<IActionResult> ForwardAsync(HttpMethod method, string operation, JsonElement? input,
            string? client, CancellationToken cancellationToken)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect)) return NotFound();
            if (redirect) return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int adminEmployeeId) || adminEmployeeId <= 0) return Challenge();
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey)) return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });
            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(method, $"api/leave-type-list-master-data-management/{operation}/{adminEmployeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                if (input.HasValue) request.Content = new StringContent(input.Value.GetRawText(), Encoding.UTF8, "application/json");
                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult { StatusCode = (int)response.StatusCode, ContentType = "application/json; charset=utf-8", Content = string.IsNullOrWhiteSpace(body) ? "{}" : body };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Leave Type master-data request failed for administrator {EmployeeId}.", adminEmployeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new { success = false, message = "Leave Type service is currently unavailable. Please try again." });
            }
        }
    }
}
