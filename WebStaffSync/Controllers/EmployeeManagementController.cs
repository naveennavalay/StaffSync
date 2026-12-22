using System;
using System.Net;
using System.Net.Http;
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
        private readonly IConfiguration _configuration; private readonly IHttpClientFactory _httpClientFactory; private readonly ILogger<EmployeeManagementController> _logger;
        public EmployeeManagementController(IConfiguration configuration, IHttpClientFactory httpClientFactory, ILogger<EmployeeManagementController> logger) { _configuration = configuration; _httpClientFactory = httpClientFactory; _logger = logger; }
        [HttpGet, ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Index(string? client) { if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null) return StatusCode(500, "Tenant configuration is missing or invalid."); if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect)) return NotFound(); if (redirect) return RedirectToAction(nameof(Index), new { client = slug }); ViewBag.ClientSlug = slug; ViewBag.EmployeeName = User.Identity?.Name ?? "Employee"; return View(); }
        [HttpGet, ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> ActiveEmployees(string? client, CancellationToken ct) => ProxyAsync(client, null, null, "active-employees", false, ct);
        [HttpGet, ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> EmployeeProfile(int employeeId, string? client, CancellationToken ct) => ProxyAsync(client, employeeId, null, "profile", false, ct);
        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> Disable(int employeeId, string? client, CancellationToken ct) => ProxyAsync(client, employeeId, null, "disable", true, ct);
        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> Delete(int employeeId, string? client, CancellationToken ct) => ProxyAsync(client, employeeId, null, "delete", true, ct);
        private async Task<IActionResult> ProxyAsync(string? client, int? target, string? unused, string operation, bool post, CancellationToken ct)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null) return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect)) return NotFound(); if (redirect) return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int adminId) || adminId <= 1) return Challenge();
            int id = target ?? 0; if ((operation != "active-employees") && id <= 1) return BadRequest(new { success = false, message = "A valid employee must be selected." });
            string key = _configuration["IntegrationService:ProfileApiKey"]; if (string.IsNullOrWhiteSpace(key)) return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });
            try { var api = _httpClientFactory.CreateClient("IntegrationService"); string path = operation == "active-employees" ? $"api/employee-management/active-employees/{adminId}" : operation == "profile" ? $"api/employee-profile/for-admin/{adminId}/{id}" : $"api/employee-management/{operation}/{adminId}/{id}"; using var req = new HttpRequestMessage(post ? HttpMethod.Post : HttpMethod.Get, path); req.Headers.Add("X-StaffSync-Profile-Key", key); using var res = await api.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct); string body = await res.Content.ReadAsStringAsync(ct); return new ContentResult { StatusCode = (int)res.StatusCode, ContentType = "application/json; charset=utf-8", Content = string.IsNullOrWhiteSpace(body) ? "{}" : body }; }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) { _logger.LogError(ex, "Employee Management {Operation} proxy failed for admin {AdminId}, target {TargetId}.", operation, adminId, target); return StatusCode((int)HttpStatusCode.BadGateway, new { success = false, message = "Employee Management service is currently unavailable. Please try again." }); }
        }
    }
}
