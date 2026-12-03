using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    [Authorize]
    public sealed class MyApprovalsController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<MyApprovalsController> _logger;

        public MyApprovalsController(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<MyApprovalsController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Index(string? client)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect))
                return NotFound();

            if (redirect)
                return RedirectToAction(nameof(Index), new { client = clientSlug });

            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, "Tenant configuration is missing or invalid.");

            ViewBag.ClientSlug = clientSlug;
            ViewBag.EmployeeName = User.Identity?.Name ?? "Employee";
            return View();
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> Pending(string? client, CancellationToken cancellationToken) =>
            Proxy(HttpMethod.Get, "pending", client, null, cancellationToken);

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> Count(string? client, CancellationToken cancellationToken) =>
            Proxy(HttpMethod.Get, "count", client, null, cancellationToken);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Process(string? client, [FromBody] ApprovalBatchRequest model,
            CancellationToken cancellationToken)
        {
            if (model?.Items == null || model.Items.Count == 0)
                return Task.FromResult<IActionResult>(BadRequest(new { success = false, message = "Select at least one request." }));

            var allowedCategories = new[] { "advance", "asset", "reimbursement" };
            var allowedStatuses = new[] { "Pending", "In Progress", "Approved", "Cancelled", "Rejected" };

            if (model.Items.Count > 100 || model.Items.Any(x =>
                x == null || x.RequestId <= 0 ||
                string.IsNullOrWhiteSpace(x.Category) ||
                !allowedCategories.Contains(x.Category, StringComparer.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(x.Status) ||
                !allowedStatuses.Contains(x.Status, StringComparer.OrdinalIgnoreCase)))
                return Task.FromResult<IActionResult>(BadRequest(new { success = false, message = "One or more approval items contain an invalid category, request ID or status. Maximum batch size is 100." }));

            if (model.Items.GroupBy(x => $"{x.Category.Trim().ToLowerInvariant()}:{x.RequestId}").Any(g => g.Count() > 1))
                return Task.FromResult<IActionResult>(BadRequest(new { success = false, message = "Duplicate request items are not allowed." }));

            return Proxy(HttpMethod.Post, "process", client, model, cancellationToken);
        }

        private async Task<IActionResult> Proxy(
            HttpMethod method, string operation, string? client,
            object? payload, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, "Tenant configuration is missing or invalid.");

            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect))
                return NotFound();

            if (redirect)
                return BadRequest("Use the canonical tenant URL and retry.");

            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, "IntegrationService:ProfileApiKey is not configured.");

            // IntegrationService endpoint contract is documented in Integration/MyApprovals-API-Contract.md.
            var endpoint = $"api/employee-approvals/{employeeId}/{operation}";
            try
            {
                var clientHttp = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(method, endpoint);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                if (payload != null)
                    request.Content = System.Net.Http.Json.JsonContent.Create(payload);

                using var response = await clientHttp.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                var mediaType = response.Content.Headers.ContentType?.MediaType ?? "";

                // Do not forward an IIS/ASP.NET HTML error page as JSON. This was
                // the cause of the browser error: Unexpected token '<', "<!DOCTYPE".
                if (!response.IsSuccessStatusCode ||
                    (!mediaType.Contains("json", StringComparison.OrdinalIgnoreCase) &&
                     !body.TrimStart().StartsWith("{", StringComparison.Ordinal) &&
                     !body.TrimStart().StartsWith("[", StringComparison.Ordinal)))
                {
                    _logger.LogWarning("My Approvals {Operation} returned HTTP {StatusCode} with content type {ContentType}.",
                        operation, (int)response.StatusCode, mediaType);
                    return StatusCode((int)HttpStatusCode.BadGateway, new
                    {
                        success = false,
                        message = "The approval service returned an invalid or unsuccessful response.",
                        upstreamStatus = (int)response.StatusCode
                    });
                }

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
                _logger.LogError(ex, "My Approvals {Operation} failed for employee {EmployeeId}.", operation, employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Approval service is currently unavailable." });
            }
        }
    }

    public sealed class ApprovalBatchRequest
    {
        public List<ApprovalUpdateItem> Items { get; set; } = new();
    }

    public sealed class ApprovalUpdateItem
    {
        public string Category { get; set; } = "";
        public int RequestId { get; set; }
        public string Status { get; set; } = "";
    }
}
