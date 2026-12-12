using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    [Authorize]
    public class MyReimbursementsController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<MyReimbursementsController> _logger;

        public MyReimbursementsController(IConfiguration configuration, IHttpClientFactory httpClientFactory, ILogger<MyReimbursementsController> logger)
        { _configuration = configuration; _httpClientFactory = httpClientFactory; _logger = logger; }

        [HttpGet]
        public IActionResult Index(string? client)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null) return StatusCode(500, "Tenant configuration is missing.");
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect)) return NotFound();
            if (redirect) return RedirectToAction(nameof(Index), new { client = slug });
            ViewBag.ClientSlug = slug;
            ViewBag.EmployeeName = User.Identity?.Name ?? "Employee";
            return View();
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> DashboardData(string? client, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null) return StatusCode(500, new { success = false, message = "Tenant configuration is missing." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect)) return NotFound(new { success = false, message = "Invalid client route." });
            if (redirect) return RedirectToAction(nameof(DashboardData), new { client = slug });
            // Employee ID is taken only from the authenticated principal; never from query/body input.
            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out var employeeId) || employeeId <= 0) return Challenge();
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (String.IsNullOrWhiteSpace(apiKey)) return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });
            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Get, $"api/employee-reimbursements/{employeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true };
                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult { StatusCode = (int)response.StatusCode, ContentType = "application/json; charset=utf-8", Content = body };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to load reimbursements for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new { success = false, message = "Reimbursement service is currently unavailable." });
            }
        }
    }
}
