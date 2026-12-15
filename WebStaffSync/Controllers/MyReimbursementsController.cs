using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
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


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateRequest(string? client, [FromBody] CreateReimbursementRequestInput model, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null) return StatusCode(500, new { success = false, message = "Tenant configuration is missing." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect)) return NotFound(new { success = false, message = "Invalid client route." });
            if (redirect) return BadRequest(new { success = false, message = "Please reload the page and try again." });
            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out var employeeId) || employeeId <= 0) return Challenge();
            if (model == null || model.ReimbID <= 0 || model.Amount <= 0 || model.RequestDate == default || model.RequestDate.Date > DateTime.Today)
                return BadRequest(new { success = false, message = "Please provide a valid reimbursement type, amount and request date." });
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (String.IsNullOrWhiteSpace(apiKey)) return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });
            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Post, $"api/employee-reimbursements/{employeeId}/requests");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(JsonSerializer.Serialize(model), Encoding.UTF8, "application/json");
                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult { StatusCode = (int)response.StatusCode, ContentType = "application/json; charset=utf-8", Content = body };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to create a reimbursement request for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new { success = false, message = "Reimbursement service is currently unavailable." });
            }
        }

        public sealed class CreateReimbursementRequestInput
        {
            public int ReimbID { get; set; }
            public decimal Amount { get; set; }
            public DateTime RequestDate { get; set; }
            public bool IncludeInNextPayslipProcess { get; set; }
            public string? Description { get; set; }
        }


        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> RoleDebug(string? client, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing." });

            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect))
                return NotFound(new { success = false, message = "Invalid client route." });

            if (redirect)
                return RedirectToAction(nameof(RoleDebug), new { client = slug });

            // Always use the authenticated employee identity.
            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (String.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"api/employee-reimbursements/{employeeId}/role-debug");

                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue
                {
                    NoCache = true,
                    NoStore = true
                };

                using var response = await api.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);

                var body = await response.Content.ReadAsStringAsync(cancellationToken);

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
                    "Unable to retrieve role information for employee {EmployeeId}.",
                    employeeId);

                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Unable to retrieve employee role information."
                });
            }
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
