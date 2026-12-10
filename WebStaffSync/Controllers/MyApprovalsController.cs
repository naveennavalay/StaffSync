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
                return Task.FromResult<IActionResult>(BadRequest(new
                {
                    success = false,
                    message = "Select at least one request."
                }));

            // Only rows explicitly marked Approved are eligible for processing.
            // Pending, In Progress, Rejected and Cancelled rows are ignored.
            var approvedItems = model.Items
                .Where(x => x != null &&
                    string.Equals(x.Status, "Approved", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (approvedItems.Count == 0)
                return Task.FromResult<IActionResult>(BadRequest(new
                {
                    success = false,
                    message = "No approved requests available for processing."
                }));

            if (approvedItems.Any(x => x.RequestId <= 0 ||
                !new[] { "advance", "asset", "reimbursement" }
                    .Contains(x.Category ?? "", StringComparer.OrdinalIgnoreCase)))
                return Task.FromResult<IActionResult>(BadRequest(new
                {
                    success = false,
                    message = "Invalid approved request or category."
                }));

            if (approvedItems.GroupBy(x =>
                    (x.Category ?? "").ToLowerInvariant() + ":" + x.RequestId)
                .Any(g => g.Count() > 1))
                return Task.FromResult<IActionResult>(BadRequest(new
                {
                    success = false,
                    message = "Duplicate approved request items are not allowed."
                }));

            // Forward only Approved rows to IntegrationService.
            var approvedModel = new ApprovalBatchRequest
            {
                Items = approvedItems
            };

            return Proxy(HttpMethod.Post, "process", client, approvedModel, cancellationToken);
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
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var clientHttp = _httpClientFactory.CreateClient("IntegrationService");

                // Temporary diagnostic timeout: the previous 30-second timeout
                // cancelled approval processing before IntegrationService replied.
                // Keep this at two minutes while the DAL timing logs identify the slow operation.
                clientHttp.Timeout = System.TimeSpan.FromMinutes(2);

                using var request = new HttpRequestMessage(method, endpoint);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                if (payload != null)
                    request.Content = System.Net.Http.Json.JsonContent.Create(payload);

                _logger.LogInformation(
                    "My Approvals {Operation} started for employee {EmployeeId}.",
                    operation, employeeId);

                using var response = await clientHttp.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                stopwatch.Stop();

                _logger.LogInformation(
                    "My Approvals {Operation} completed for employee {EmployeeId}. " +
                    "HTTP status: {StatusCode}; duration: {DurationMs} ms.",
                    operation, employeeId, (int)response.StatusCode,
                    stopwatch.ElapsedMilliseconds);

                // Approval queues are live workflow data; never serve a cached response.
                Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
                Response.Headers["Pragma"] = "no-cache";
                Response.Headers["Expires"] = "0";

                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Preserve cancellation initiated by the browser/request pipeline.
                throw;
            }
            catch (OperationCanceledException ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex,
                    "My Approvals {Operation} timed out for employee {EmployeeId} " +
                    "after {DurationMs} ms.",
                    operation, employeeId, stopwatch.ElapsedMilliseconds);

                return StatusCode((int)HttpStatusCode.GatewayTimeout, new
                {
                    success = false,
                    message = "Approval processing timed out. Verify the request status before retrying."
                });
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex,
                    "My Approvals {Operation} failed for employee {EmployeeId} " +
                    "after {DurationMs} ms.",
                    operation, employeeId, stopwatch.ElapsedMilliseconds);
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
