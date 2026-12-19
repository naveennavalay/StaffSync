using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    /// <summary>
    /// Authenticated employee proxy for saving an advance repayment.
    /// The employee identity is always taken from the login cookie.
    /// </summary>
    [Authorize]
    public class MyAdvanceRepaymentController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<MyAdvanceRepaymentController> _logger;

        public MyAdvanceRepaymentController(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<MyAdvanceRepaymentController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> Save(
            [FromBody] AdvanceRepaymentSaveModel model,
            string? client,
            CancellationToken cancellationToken)
        {
            if (model == null || model.RequestId <= 0 ||
                string.IsNullOrWhiteSpace(model.RequestCode) ||
                string.IsNullOrWhiteSpace(model.RepaymentDate) ||
                model.Amount <= 0 ||
                (model.PaymentType != "Dr" && model.PaymentType != "Cr"))
                return BadRequest(new { success = false, message = "Please provide valid repayment details." });

            if (!DateTime.TryParseExact(model.RepaymentDate, "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out _))
                return BadRequest(new { success = false, message = "Invalid repayment date." });

            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });

            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect))
                return NotFound(new { success = false, message = "The requested client could not be resolved." });

            if (redirect)
                return BadRequest(new { success = false, message = "Please reload the page using the correct client address." });

            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out var employeeId) || employeeId <= 0)
                return Unauthorized(new { success = false, message = "Your employee login could not be verified. Please sign in again." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Post, $"api/employee-advances/repayments/{employeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(
                    JsonSerializer.Serialize(model), Encoding.UTF8, "application/json");

                using var response = await api.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (string.IsNullOrWhiteSpace(body))
                    body = JsonSerializer.Serialize(new
                    {
                        success = false,
                        message = "Advance service returned an empty response."
                    });

                if (!response.IsSuccessStatusCode)
                    _logger.LogWarning(
                        "Advance repayment save returned HTTP {StatusCode} for employee {EmployeeId}.",
                        (int)response.StatusCode, employeeId);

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
                _logger.LogError(ex, "Unable to save advance repayment for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Advance repayment service is currently unavailable." });
            }
        }
    }

    public class AdvanceRepaymentSaveModel
    {
        public int RequestId { get; set; }
        public string RequestCode { get; set; } = string.Empty;
        public string RepaymentDate { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string PaymentType { get; set; } = "Dr";
        public string Comments { get; set; } = string.Empty;
    }
}
