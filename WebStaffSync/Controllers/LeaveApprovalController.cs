using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    [Authorize(Roles = "Global Administrator")]
    public sealed class LeaveApprovalController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<LeaveApprovalController> _logger;

        public LeaveApprovalController(IConfiguration configuration,
            IHttpClientFactory httpClientFactory, ILogger<LeaveApprovalController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Index(string? client)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect))
                return NotFound();
            if (redirect) return RedirectToAction(nameof(Index), new { client = slug });
            ViewBag.ClientSlug = slug;
            ViewBag.EmployeeName = User.Identity?.Name ?? "Administrator";
            return View();
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> Pending(string? client, CancellationToken cancellationToken) =>
            ForwardAsync(HttpMethod.Get, client, "pending", null, cancellationToken);

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> Approve(string? client, [FromBody] LeaveDecisionInput input,
            CancellationToken cancellationToken) =>
            DecideAsync(client, input, "approve", cancellationToken);

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> Reject(string? client, [FromBody] LeaveDecisionInput input,
            CancellationToken cancellationToken) =>
            DecideAsync(client, input, "reject", cancellationToken);

        private Task<IActionResult> DecideAsync(string? client, LeaveDecisionInput input,
            string operation, CancellationToken cancellationToken)
        {
            if (input == null || input.LeaveTRID <= 0 || input.EmpID <= 0)
                return Task.FromResult<IActionResult>(BadRequest(new
                {
                    success = false,
                    message = "Invalid leave transaction."
                }));
            return ForwardAsync(HttpMethod.Post, client, operation, input, cancellationToken);
        }

        private async Task<IActionResult> ForwardAsync(HttpMethod method, string? client,
            string operation, LeaveDecisionInput? input, CancellationToken cancellationToken)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect))
                return NotFound();
            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var approverText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(approverText, out var approverId) || approverId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new
                {
                    success = false,
                    message = "IntegrationService:ProfileApiKey is not configured."
                });

            var stopwatch = Stopwatch.StartNew();
            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");

                // Leave rejection updates several database records. Allow sufficient
                // time for IntegrationService to finish and return its response.
                api.Timeout = TimeSpan.FromMinutes(2);

                var endpoint = operation == "pending"
                    ? "api/leave-approvals/pending?approverId=" + approverId
                    : "api/leave-approvals/" + operation;

                using var request = new HttpRequestMessage(method, endpoint);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);

                if (method == HttpMethod.Post)
                {
                    var payload = new
                    {
                        leaveTRID = input!.LeaveTRID,
                        empID = input.EmpID,
                        approverID = approverId,
                        comments = input.Comments ?? string.Empty
                    };
                    request.Content = new StringContent(
                        JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                }

                _logger.LogInformation(
                    "Leave approval proxy {Operation} started. ApproverID={ApproverID}; LeaveTRID={LeaveTRID}; EmployeeID={EmployeeID}.",
                    operation, approverId, input?.LeaveTRID, input?.EmpID);

                using var response = await api.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                stopwatch.Stop();

                _logger.LogInformation(
                    "Leave approval proxy {Operation} completed. HTTP={StatusCode}; DurationMs={DurationMs}; ApproverID={ApproverID}; LeaveTRID={LeaveTRID}.",
                    operation, (int)response.StatusCode, stopwatch.ElapsedMilliseconds,
                    approverId, input?.LeaveTRID);

                Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
                Response.Headers["Pragma"] = "no-cache";
                Response.Headers["Expires"] = "0";

                // Preserve the actual IntegrationService status and response body.
                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = string.IsNullOrWhiteSpace(response.Content.Headers.ContentType?.ToString())
                        ? "application/json; charset=utf-8"
                        : response.Content.Headers.ContentType.ToString(),
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex,
                    "Leave approval proxy {Operation} timed out after {DurationMs} ms. ApproverID={ApproverID}; LeaveTRID={LeaveTRID}. Verify transaction state before retrying.",
                    operation, stopwatch.ElapsedMilliseconds, approverId, input?.LeaveTRID);

                return StatusCode((int)HttpStatusCode.GatewayTimeout, new
                {
                    success = false,
                    message = "Leave approval processing timed out. The database update may already have completed. Refresh the pending requests and verify the leave status before retrying."
                });
            }
            catch (HttpRequestException ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex,
                    "Leave approval proxy {Operation} could not communicate with IntegrationService after {DurationMs} ms. ApproverID={ApproverID}; LeaveTRID={LeaveTRID}.",
                    operation, stopwatch.ElapsedMilliseconds, approverId, input?.LeaveTRID);

                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Unable to receive a response from the leave approval service. Refresh the pending requests and verify the leave status before retrying."
                });
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex,
                    "Leave approval proxy {Operation} failed after {DurationMs} ms. ApproverID={ApproverID}; LeaveTRID={LeaveTRID}.",
                    operation, stopwatch.ElapsedMilliseconds, approverId, input?.LeaveTRID);

                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Leave approval service could not complete the response. Refresh the pending requests and verify the leave status before retrying."
                });
            }
        }
    }

    public sealed class LeaveDecisionInput
    {
        public int LeaveTRID { get; set; }
        public int EmpID { get; set; }
        public string? Comments { get; set; }
    }
}
