using System;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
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

        public MyReimbursementsController(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<MyReimbursementsController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? client,
            CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, "Tenant configuration is missing.");

            if (!TenantRouteHelper.TryResolve(
                client, _configuration, out var slug, out var redirect))
                return NotFound();

            if (redirect)
                return RedirectToAction(nameof(Index), new { client = slug });

            ViewBag.ClientSlug = slug;
            ViewBag.EmployeeName = User.Identity?.Name ?? "Employee";

            // Keep payment-menu access disabled unless the trusted role lookup confirms
            // that the authenticated employee is an active Global Administrator.
            ViewBag.IsGlobalAdmin = false;

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                _logger.LogError("IntegrationService:ProfileApiKey is not configured.");
                return StatusCode(500, "IntegrationService API key is missing.");
            }

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"api/employee-reimbursements/{employeeId}/role-debug");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);

                using var response = await api.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);

                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.IsSuccessStatusCode && !string.IsNullOrWhiteSpace(body))
                {
                    using var document = JsonDocument.Parse(body);
                    var root = document.RootElement;

                    if (TryGetPropertyIgnoreCase(root, "success", out var successElement)
                        && successElement.ValueKind == JsonValueKind.True
                        && TryGetPropertyIgnoreCase(root, "roleInformation", out var roleInfo)
                        && roleInfo.ValueKind == JsonValueKind.Object)
                    {
                        var roleTitle = GetString(roleInfo, "roleTitle");
                        var roleActive = GetBoolean(roleInfo, "roleIsActive", true);
                        var roleDeleted = GetBoolean(roleInfo, "roleIsDeleted", false);
                        var userActive = GetBoolean(roleInfo, "isActive", true);
                        var userDeleted = GetBoolean(roleInfo, "isDeleted", false);

                        ViewBag.IsGlobalAdmin =
                            string.Equals(
                                roleTitle,
                                "Global Administrator",
                                StringComparison.OrdinalIgnoreCase)
                            && roleActive
                            && !roleDeleted
                            && userActive
                            && !userDeleted;
                    }
                    else
                    {
                        _logger.LogWarning(
                            "Role lookup returned an unexpected response for employee {EmployeeId}.",
                            employeeId);
                    }
                }
                else
                {
                    _logger.LogWarning(
                        "Role lookup failed for employee {EmployeeId}. HTTP status: {StatusCode}.",
                        employeeId,
                        (int)response.StatusCode);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // The page remains available, but privileged payment actions stay hidden.
                _logger.LogError(
                    ex,
                    "Unable to resolve reimbursement permissions for employee {EmployeeId}.",
                    employeeId);
            }

            return View();
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> DashboardData(
            string? client,
            CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing." });

            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect))
                return NotFound(new { success = false, message = "Invalid client route." });

            if (redirect)
                return RedirectToAction(nameof(DashboardData), new { client = slug });

            // Employee ID is taken only from the authenticated principal; never from query/body input.
            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"api/employee-reimbursements/{employeeId}");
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
                _logger.LogError(
                    ex,
                    "Unable to load reimbursements for employee {EmployeeId}.",
                    employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Reimbursement service is currently unavailable."
                });
            }
        }

        private static bool TryGetPropertyIgnoreCase(
            JsonElement element,
            string propertyName,
            out JsonElement value)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (string.Equals(
                        property.Name,
                        propertyName,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        value = property.Value;
                        return true;
                    }
                }
            }

            value = default;
            return false;
        }

        private static string GetString(JsonElement element, string propertyName)
        {
            return TryGetPropertyIgnoreCase(element, propertyName, out var value)
                   && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? string.Empty
                : string.Empty;
        }

        private static bool GetBoolean(
            JsonElement element,
            string propertyName,
            bool defaultValue)
        {
            if (!TryGetPropertyIgnoreCase(element, propertyName, out var value))
                return defaultValue;

            if (value.ValueKind == JsonValueKind.True) return true;
            if (value.ValueKind == JsonValueKind.False) return false;
            if (value.ValueKind == JsonValueKind.String
                && bool.TryParse(value.GetString(), out var parsed))
                return parsed;

            return defaultValue;
        }


        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> PendingPaymentRequests(
            string? client,
            CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new
                {
                    success = false,
                    message = "Tenant configuration is missing."
                });

            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect))
                return NotFound(new
                {
                    success = false,
                    message = "Invalid client route."
                });

            if (redirect)
                return RedirectToAction(nameof(PendingPaymentRequests), new { client = slug });

            // Always resolve the employee from the authenticated session.
            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(idText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];

            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new
                {
                    success = false,
                    message = "IntegrationService:ProfileApiKey is not configured."
                });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");

                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"api/employee-reimbursements/{employeeId}");

                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Headers.CacheControl =
                    new System.Net.Http.Headers.CacheControlHeaderValue
                    {
                        NoCache = true,
                        NoStore = true
                    };

                using var response = await api.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);

                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    return new ContentResult
                    {
                        StatusCode = (int)response.StatusCode,
                        ContentType = "application/json; charset=utf-8",
                        Content = body
                    };
                }

                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;

                // Clone each row so it remains valid after the JsonDocument is disposed.
                var approved = root.TryGetProperty("approvedRequests", out var approvedRows)
                    ? approvedRows.EnumerateArray().Select(row => row.Clone()).ToList()
                    : new List<JsonElement>();

                var transactions = root.TryGetProperty("approvedTransactions", out var transactionRows)
                    ? transactionRows.EnumerateArray().Select(row => row.Clone()).ToList()
                    : new List<JsonElement>();

                var paymentRequests = approved.Select(row =>
                {
                    string approvalCode = row.TryGetProperty("approvalRequestCode", out var aCode)
                        ? aCode.GetString() ?? string.Empty : string.Empty;

                    var requestTransactions = transactions
                        .Where(t =>
                            t.TryGetProperty("approvalRequestCode", out var txApprovalCode) &&
                            string.Equals(txApprovalCode.GetString(), approvalCode,
                                StringComparison.OrdinalIgnoreCase))
                        // Match the WinForms DAL: the latest ledger row is the one
                        // with the greatest ReimbRequestDetailID (transactionId).
                        // Transaction dates are not guaranteed to be chronological.
                        .OrderByDescending(t =>
                            t.TryGetProperty("transactionId", out var detailId) &&
                            detailId.TryGetInt32(out var parsedDetailId)
                                ? parsedDetailId : 0)
                        .ThenByDescending(t =>
                            t.TryGetProperty("orderId", out var order) && order.TryGetInt32(out var orderId)
                                ? orderId : 0)
                        .ToList();

                    var latest = requestTransactions.FirstOrDefault();
                    if (latest.ValueKind == JsonValueKind.Undefined)
                        return (object?)null;

                    decimal balance = latest.TryGetProperty("closingBalance", out var closing)
                        ? closing.GetDecimal() : 0m;
                    if (balance <= 0m)
                        return (object?)null;

                    return new
                    {
                        // ReimbRequestID is the payment ledger request ID required by
                        // PaymentRequestDetails and SavePayment (not the approval row ID).
                        requestId = latest.TryGetProperty("transactionRequestId", out var transactionId)
                            ? transactionId.GetInt32() : 0,
                        requestCode = latest.TryGetProperty("transactionRequestCode", out var transactionCode)
                            ? transactionCode.GetString() ?? approvalCode : approvalCode,
                        reimbursementType = latest.TryGetProperty("reimbursementTitle", out var title)
                            ? title.GetString() ?? string.Empty : string.Empty,
                        description = latest.TryGetProperty("description", out var description)
                            ? description.GetString() ?? string.Empty : string.Empty,
                        requestDate = latest.TryGetProperty("transactionRequestDate", out var requestDate)
                            ? requestDate : default,
                        requestStatus = latest.TryGetProperty("transactionRequestStatus", out var requestStatus)
                            ? requestStatus.GetString() ?? "In Progress" : "In Progress",
                        lastPayDate = latest.TryGetProperty("transactionDate", out var lastDate)
                            ? lastDate : default,
                        outstandingBalance = balance,
                        comments = latest.TryGetProperty("comments", out var comments)
                            ? comments.GetString() ?? string.Empty : string.Empty
                    };
                })
                .Where(x => x != null)
                .ToList();

                return Json(new
                {
                    success = true,
                    data = paymentRequests
                });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to load pending reimbursement payments for employee {EmployeeId}.",
                    employeeId);

                return StatusCode(502, new
                {
                    success = false,
                    message = "Unable to load pending reimbursement payments."
                });
            }
        }


        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> PaymentRequestDetails(
            string? client, int requestId, CancellationToken cancellationToken)
        {
            if (requestId <= 0)
                return BadRequest(new { success = false, message = "A valid reimbursement request is required." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect))
                return NotFound(new { success = false, message = "Invalid client route." });
            if (redirect)
                return RedirectToAction(nameof(PaymentRequestDetails), new { client = slug, requestId });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService API key is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Get, $"api/employee-reimbursements/{employeeId}/payments/{requestId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true };
                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to load reimbursement payment details for employee {EmployeeId}, request {RequestId}.", employeeId, requestId);
                return StatusCode(502, new { success = false, message = "Unable to load the selected reimbursement request." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePayment(
            string? client, [FromBody] SavePaymentInput? model, CancellationToken cancellationToken)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect))
                return NotFound(new { success = false, message = "Invalid client route." });
            if (redirect)
                return BadRequest(new { success = false, message = "Please reload the page using the configured client route." });
            if (model == null || model.RequestId <= 0)
                return BadRequest(new { success = false, message = "Please select a reimbursement request." });
            if (model.Amount <= 0m)
                return BadRequest(new { success = false, message = "Payment amount must be greater than zero." });
            if (model.PaymentDate == default || model.PaymentDate.Date > DateTime.Today)
                return BadRequest(new { success = false, message = "Payment date cannot be in the future." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out var employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService API key is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Post, $"api/employee-reimbursements/{employeeId}/payments");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(
                    JsonSerializer.Serialize(new
                    {
                        requestId = model.RequestId,
                        paymentDate = model.PaymentDate.Date,
                        amount = model.Amount,
                        comments = model.Comments ?? string.Empty
                    }),
                    System.Text.Encoding.UTF8, "application/json");

                using var response = await api.SendAsync(request, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to save reimbursement payment for employee {EmployeeId}, request {RequestId}.", employeeId, model.RequestId);
                return StatusCode(502, new { success = false, message = "Unable to save the reimbursement payment." });
            }
        }

        public sealed class SavePaymentInput
        {
            public int RequestId { get; set; }
            public DateTime PaymentDate { get; set; }
            public decimal Amount { get; set; }
            public string? Comments { get; set; }
        }

    }
}
