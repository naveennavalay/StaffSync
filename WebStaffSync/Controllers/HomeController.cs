using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;
using WebStaffSync.Models;

namespace WebStaffSync.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;

        public HomeController(
            ILogger<HomeController> logger,
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory)
        {
            _logger = logger;
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Index(string? client)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, "Tenant:ClientSlug is missing or invalid in WebStaffSync configuration.");

            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect))
                return NotFound();

            if (redirect)
                return RedirectToAction(nameof(Index), new { client = clientSlug });

            ViewBag.EmployeeName = User.Identity?.Name ?? "Employee";
            ViewBag.ClientSlug = clientSlug;
            return View();
        }

        // Same-origin proxy: employee identity is read only from the protected cookie.
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> AttendanceState(string? client, CancellationToken cancellationToken)
        {
            if (!TryResolveEmployee(client, out var employeeId, out var error))
                return error!;

            return await ForwardAttendanceRequest(
                HttpMethod.Get, "State", employeeId, cancellationToken);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AttendanceLogin(string? client, CancellationToken cancellationToken)
        {
            if (!TryResolveEmployee(client, out var employeeId, out var error))
                return error!;

            return await ForwardAttendanceRequest(
                HttpMethod.Post, "Login", employeeId, cancellationToken);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AttendanceLogout(string? client, CancellationToken cancellationToken)
        {
            if (!TryResolveEmployee(client, out var employeeId, out var error))
                return error!;

            return await ForwardAttendanceRequest(
                HttpMethod.Post, "Logout", employeeId, cancellationToken);
        }

        private bool TryResolveEmployee(string? client, out int employeeId, out IActionResult? error)
        {
            employeeId = 0;
            error = null;

            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
            {
                error = StatusCode(500, "Tenant configuration is missing or invalid.");
                return false;
            }

            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
            {
                error = NotFound();
                return false;
            }

            if (redirect)
            {
                error = BadRequest("Use the canonical tenant URL and retry.");
                return false;
            }

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out employeeId) || employeeId <= 0)
            {
                error = Challenge();
                return false;
            }

            return true;
        }

        private async Task<IActionResult> ForwardAttendanceRequest(
            HttpMethod method, string operation, int employeeId, CancellationToken cancellationToken)
        {
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, "IntegrationService:ProfileApiKey is not configured.");

            var endpointTemplate = _configuration[$"IntegrationService:Attendance{operation}Endpoint"];
            if (string.IsNullOrWhiteSpace(endpointTemplate))
            {
                endpointTemplate = operation switch
                {
                    "State" => "api/employee-attendance/{employeeId}/state",
                    "Login" => "api/employee-attendance/{employeeId}/login",
                    "Logout" => "api/employee-attendance/{employeeId}/logout",
                    _ => throw new InvalidOperationException("Unsupported attendance operation.")
                };
            }

            var endpoint = endpointTemplate.Replace(
                "{employeeId}", employeeId.ToString(), StringComparison.OrdinalIgnoreCase);

            try
            {
                var client = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(method, endpoint);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);

                using var response = await client.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "WebStaffSync attendance {Operation} request failed for employee {EmployeeId}.",
                    operation, employeeId);

                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Attendance service is currently unavailable. Please try again." });
            }
        }


        // Dashboard-only read model. It calls the existing employee APIs and does not
        // alter any module workflow or accept an employee ID from the browser.
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> DashboardSummary(string? client, CancellationToken cancellationToken)
        {
            if (!TryResolveEmployee(client, out var employeeId, out var error))
                return error!;

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            var month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var requests = new[]
            {
                new DashboardApiRequest("attendance",
                    $"api/employee-attendance/{employeeId}/month?month={month:yyyy-MM-dd}", apiKey),
                new DashboardApiRequest("leaves", $"api/employee-leaves/{employeeId}", apiKey),
                new DashboardApiRequest("advances", $"api/employee-advances/{employeeId}", apiKey),
                new DashboardApiRequest("assets", $"api/employee-assets/{employeeId}", apiKey),
                new DashboardApiRequest("reimbursements", $"api/employee-reimbursements/{employeeId}", apiKey),
                new DashboardApiRequest("highlights", $"api/employee-dashboard-highlights/{employeeId}", apiKey)
            };

            try
            {
                var results = await Task.WhenAll(requests.Select(x =>
                    ReadDashboardApiAsync(x, cancellationToken)));

                var byName = results.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
                var attendance = byName["attendance"];
                var leaves = byName["leaves"];
                var advances = byName["advances"];
                var assets = byName["assets"];
                var reimbursements = byName["reimbursements"];
                var highlights = byName["highlights"];

                return Json(new
                {
                    success = true,
                    month = month.ToString("MMM yyyy", System.Globalization.CultureInfo.InvariantCulture),
                    attendance = BuildAttendanceCard(attendance),
                    leaves = BuildLeaveCard(leaves),
                    advances = BuildAdvanceCard(advances),
                    assets = BuildAssetCard(assets),
                    reimbursements = BuildReimbursementCard(reimbursements),
                    peopleHighlights = BuildPeopleHighlights(highlights),
                    payslips = new
                    {
                        available = false,
                        heading = "Payslip summary API is not available",
                        kpis = new[] { Kpi("Latest net salary", "Not connected"), Kpi("Gross salary", "—"),
                            Kpi("FY earnings", "—"), Kpi("FY deductions", "—"), Kpi("FY net salary", "—"), Kpi("Latest month", "—") }
                    }
                });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to build employee dashboard summary for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Dashboard information is temporarily unavailable." });
            }
        }


        private static object BuildPeopleHighlights(DashboardApiResult result)
        {
            if (!result.Success)
                return new { available = false, message = "People information could not be loaded." };

            var root = result.Root;
            return new
            {
                available = true,
                birthdayToday = FirstArray(root, "birthdayToday"),
                upcomingBirthdays = FirstArray(root, "upcomingBirthdays"),
                workAnniversaryToday = FirstArray(root, "workAnniversaryToday"),
                upcomingWorkAnniversaries = FirstArray(root, "upcomingWorkAnniversaries"),
                peopleOnLeaveToday = FirstArray(root, "peopleOnLeaveToday"),
                joinedToday = FirstArray(root, "joinedToday"),
                recentlyJoined = FirstArray(root, "recentlyJoined")
            };
        }

        private sealed class DashboardApiRequest
        {
            public DashboardApiRequest(string name, string endpoint, string apiKey)
            { Name = name; Endpoint = endpoint; ApiKey = apiKey; }
            public string Name { get; }
            public string Endpoint { get; }
            public string ApiKey { get; }
        }

        private sealed class DashboardApiResult
        {
            public string Name { get; set; } = "";
            public bool Success { get; set; }
            public JsonElement Root { get; set; }
        }

        private async Task<DashboardApiResult> ReadDashboardApiAsync(
            DashboardApiRequest item, CancellationToken cancellationToken)
        {
            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Get, item.Endpoint);
                request.Headers.Add("X-StaffSync-Profile-Key", item.ApiKey);
                request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue
                { NoCache = true, NoStore = true };

                using var response = await api.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Dashboard {Module} API returned HTTP {StatusCode}.",
                        item.Name, (int)response.StatusCode);
                    return new DashboardApiResult { Name = item.Name, Success = false };
                }

                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                if (string.IsNullOrWhiteSpace(body))
                    return new DashboardApiResult { Name = item.Name, Success = false };

                using var document = JsonDocument.Parse(body);
                var root = document.RootElement.Clone();
                bool success = !TryProperty(root, "success", out var successNode) ||
                               successNode.ValueKind != JsonValueKind.False;
                return new DashboardApiResult { Name = item.Name, Success = success, Root = root };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            { throw; }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Dashboard {Module} API could not be loaded.", item.Name);
                return new DashboardApiResult { Name = item.Name, Success = false };
            }
        }

        private static object BuildAttendanceCard(DashboardApiResult result)
        {
            if (!result.Success) return UnavailableCard("Unavailable", "Attendance information could not be loaded.");
            var summary = Property(result.Root, "summary");
            var present = NullableDecimal(summary, "presentDays", "TotalPresent");
            var leave = NullableDecimal(summary, "paidLeaveDays", "TotalPaidLeave");
            var lop = NullableDecimal(summary, "lossOfPayDays", "TotalLossOfPay");
            var absent = NullableDecimal(summary, "absentDays", "TotalAbsent", "absenceDays");
            var late = NullableDecimal(summary, "lateArrivals", "lateCount", "totalLateDays");
            var percentage = NullableDecimal(summary, "attendancePercentage", "AttendancePercentage");
            return Card("Attendance this month", new[]
            {
                Kpi("Present", FormatDays(present)), Kpi("Absent", FormatDays(absent)),
                Kpi("Paid leave", FormatDays(leave)), Kpi("LOP", FormatDays(lop)),
                Kpi("Late arrivals", FormatCount(late)), Kpi("Attendance", FormatPercent(percentage))
            });
        }

        private static object BuildLeaveCard(DashboardApiResult result)
        {
            if (!result.Success) return UnavailableCard("Unavailable", "Leave information could not be loaded.");
            var summary = Property(result.Root, "summary");
            var allotted = NullableDecimal(summary, "totalAllotted", "totalEntitlement", "totalLeaves");
            var used = NullableDecimal(summary, "totalUsed", "usedLeaves");
            var balance = NullableDecimal(summary, "totalBalance", "availableLeave");
            var history = FirstArray(result.Root, "history", "leaveHistory", "leaveRequests");
            return Card("Leave overview", new[]
            {
                Kpi("Entitled", FormatDays(allotted)), Kpi("Availed", FormatDays(used)),
                Kpi("Available", FormatDays(balance)), Kpi("Pending", FormatCount(CountByStatus(history, "Pending"))),
                Kpi("Approved", FormatCount(CountByStatus(history, "Approved"))),
                Kpi("Rejected", FormatCount(CountByStatus(history, "Rejected")))
            });
        }

        private static object BuildAdvanceCard(DashboardApiResult result)
        {
            if (!result.Success) return UnavailableCard("Unavailable", "Advance information could not be loaded.");
            var summary = Property(result.Root, "summary");
            var requested = NullableDecimal(summary, "totalRequested", "totalRequestedAmount", "requestedAmount");
            var approved = NullableDecimal(summary, "totalApproved", "totalApprovedAmount", "approvedAmount", "totalIssued", "totalDisbursed");
            var repaid = NullableDecimal(summary, "totalRepaid", "totalRepaidAmount", "repaidAmount", "totalRecovered");
            var outstanding = NullableDecimal(summary, "totalOutstanding", "outstandingAmount", "outstandingBalance");
            var rows = FirstArray(result.Root, "advanceRequests", "requests", "advances", "advanceHistory");
            return Card("Advance overview", new[]
            {
                Kpi("Requested", FormatMoney(requested)), Kpi("Approved / issued", FormatMoney(approved)),
                Kpi("Repaid", FormatMoney(repaid)), Kpi("Outstanding", FormatMoney(outstanding)),
                Kpi("Requests", FormatCount(ArrayCount(rows))),
                Kpi("Pending", FormatCount(CountByStatus(rows, "Pending")))
            });
        }

        private static object BuildAssetCard(DashboardApiResult result)
        {
            if (!result.Success) return UnavailableCard("Unavailable", "Asset information could not be loaded.");
            var assigned = FirstArray(result.Root, "assignedAssets", "assetAllotments", "assets", "allotments");
            var requests = FirstArray(result.Root, "assetRequests", "requests", "pendingRequests");
            var returns = FirstArray(result.Root, "assetReturns", "returnRequests", "pendingReturns");
            decimal quantity = 0m;
            if (assigned.ValueKind == JsonValueKind.Array)
                foreach (var row in assigned.EnumerateArray())
                    quantity += NullableDecimal(row, "quantity", "allottedQuantity", "assetQuantity") ?? 1m;
            return Card("Asset overview", new[]
            {
                Kpi("Assigned assets", FormatCount(ArrayCount(assigned))), Kpi("Total quantity", FormatCount(quantity)),
                Kpi("Categories", FormatCount(CountDistinct(assigned, "assetCategory", "categoryName", "category"))),
                Kpi("Pending requests", FormatCount(CountByStatus(requests, "Pending"))),
                Kpi("Pending allotments", FormatCount(CountByStatus(requests, "Pending with Second Approver"))),
                Kpi("Pending returns", FormatCount(CountByStatus(returns, "Pending")))
            });
        }

        private static object BuildReimbursementCard(DashboardApiResult result)
        {
            if (!result.Success)
                return UnavailableCard("Unavailable", "Reimbursement information could not be loaded.");

            // The reimbursement page's source API exposes approvedRequests and
            // approvedTransactions. Paid/outstanding are therefore derived from
            // the latest ledger balance per approval request when the API does not
            // provide explicit summary values. This mirrors the same latest-ledger
            // selection used by PendingPaymentRequests (greatest transactionId).
            var summary = Property(result.Root, "summary");
            var requested = NullableDecimal(summary,
                "totalRequestedAmount", "requestedAmount", "totalRequested");
            var approved = NullableDecimal(summary,
                "totalApprovedAmount", "approvedAmount", "totalApproved");
            var paid = NullableDecimal(summary,
                "totalPaidAmount", "paidAmount", "totalPaid", "totalSettledAmount");
            var outstanding = NullableDecimal(summary,
                "outstandingAmount", "totalOutstanding", "outstandingReimbursementAmount", "pendingPaymentAmount");

            var approvedRequests = FirstArray(result.Root,
                "approvedRequests", "approvedReimbursements", "approvedClaims");
            var approvedTransactions = FirstArray(result.Root,
                "approvedTransactions", "reimbursementTransactions", "paymentTransactions");

            if ((!paid.HasValue || !outstanding.HasValue) &&
                TryCalculateApprovedLedgerBalances(approvedRequests, approvedTransactions,
                    out var ledgerPaid, out var ledgerOutstanding))
            {
                if (!outstanding.HasValue) outstanding = ledgerOutstanding;
                if (!paid.HasValue)
                    paid = approved.HasValue
                        ? Math.Max(0m, approved.Value - ledgerOutstanding)
                        : ledgerPaid;
            }

            // Pending approval and pending payment are separate workflow states.
            // Keep their counts based on the request collections, not payment rows.
            var pendingRequests = FirstArray(result.Root,
                "pendingRequests", "pendingApprovalRequests", "reimbursementRequests",
                "reimbursements", "requests", "history");
            var pendingApprovalCount = CountStatusMatches(pendingRequests,
                new[] { "status", "requestStatus", "approvalStatus" },
                "Pending", "Pending Approval", "Pending with First Approver", "Pending with Second Approver");

            int pendingPaymentCount = 0;
            if (approvedRequests.ValueKind == JsonValueKind.Array &&
                approvedTransactions.ValueKind == JsonValueKind.Array)
            {
                pendingPaymentCount = CountApprovedRequestsWithOutstandingBalance(
                    approvedRequests, approvedTransactions);
            }
            else
            {
                pendingPaymentCount = CountStatusMatches(pendingRequests,
                    new[] { "status", "requestStatus", "paymentStatus" },
                    "Pending Payment", "Pending for Payment", "Partially Paid");
            }

            return Card("Reimbursement overview", new[]
            {
                Kpi("Requested", FormatMoney(requested)), Kpi("Approved", FormatMoney(approved)),
                Kpi("Paid", FormatMoney(paid)), Kpi("Outstanding", FormatMoney(outstanding)),
                Kpi("Pending approval", FormatCount(pendingApprovalCount)),
                Kpi("Pending payment", FormatCount(pendingPaymentCount))
            });
        }

        private static bool TryCalculateApprovedLedgerBalances(
            JsonElement approvedRequests,
            JsonElement approvedTransactions,
            out decimal paid,
            out decimal outstanding)
        {
            paid = 0m;
            outstanding = 0m;

            if (approvedRequests.ValueKind != JsonValueKind.Array ||
                approvedTransactions.ValueKind != JsonValueKind.Array)
                return false;

            decimal approvedAmount = 0m;
            bool foundAnyRequest = false;

            foreach (var approval in approvedRequests.EnumerateArray())
            {
                var approvalCode = FirstString(approval,
                    "approvalRequestCode", "requestCode", "reimbursementRequestCode");
                if (string.IsNullOrWhiteSpace(approvalCode))
                    return false;

                var matchingTransactions = approvedTransactions.EnumerateArray()
                    .Where(t => string.Equals(
                        FirstString(t, "approvalRequestCode", "requestCode", "reimbursementRequestCode"),
                        approvalCode, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(t => NullableDecimal(t, "transactionId", "reimbRequestDetailID", "detailId") ?? 0m)
                    .ThenByDescending(t => NullableDecimal(t, "orderId") ?? 0m)
                    .ToList();

                if (matchingTransactions.Count == 0)
                    return false;

                var latest = matchingTransactions[0];
                var closingBalance = NullableDecimal(latest,
                    "closingBalance", "closingAmount", "cBalance", "outstandingBalance");
                if (!closingBalance.HasValue)
                    return false;

                var requestAmount = NullableDecimal(approval,
                    "approvedAmount", "approvalAmount", "requestAmount", "reimbursementAmount", "amount");
                if (requestAmount.HasValue)
                    approvedAmount += requestAmount.Value;

                outstanding += Math.Max(0m, closingBalance.Value);
                foundAnyRequest = true;
            }

            if (!foundAnyRequest)
                return false;

            // Prefer approved amount supplied by the same API summary when available;
            // this helper's amount is used only as a fallback if the summary is absent.
            paid = Math.Max(0m, approvedAmount - outstanding);
            return true;
        }

        private static int CountApprovedRequestsWithOutstandingBalance(
            JsonElement approvedRequests, JsonElement approvedTransactions)
        {
            if (approvedRequests.ValueKind != JsonValueKind.Array ||
                approvedTransactions.ValueKind != JsonValueKind.Array)
                return 0;

            int count = 0;
            foreach (var approval in approvedRequests.EnumerateArray())
            {
                var approvalCode = FirstString(approval,
                    "approvalRequestCode", "requestCode", "reimbursementRequestCode");
                if (string.IsNullOrWhiteSpace(approvalCode)) continue;

                var latest = approvedTransactions.EnumerateArray()
                    .Where(t => string.Equals(
                        FirstString(t, "approvalRequestCode", "requestCode", "reimbursementRequestCode"),
                        approvalCode, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(t => NullableDecimal(t, "transactionId", "reimbRequestDetailID", "detailId") ?? 0m)
                    .ThenByDescending(t => NullableDecimal(t, "orderId") ?? 0m)
                    .FirstOrDefault();

                if (latest.ValueKind != JsonValueKind.Undefined &&
                    (NullableDecimal(latest, "closingBalance", "closingAmount", "cBalance", "outstandingBalance") ?? 0m) > 0m)
                    count++;
            }
            return count;
        }

        private static string FirstString(JsonElement element, params string[] names)
        {
            foreach (var name in names)
            {
                var value = Property(element, name);
                if (value.ValueKind == JsonValueKind.String)
                    return value.GetString() ?? string.Empty;
            }
            return string.Empty;
        }

        private static int CountStatusMatches(
            JsonElement rows, string[] statusProperties, params string[] statuses)
        {
            if (rows.ValueKind != JsonValueKind.Array) return 0;
            return rows.EnumerateArray().Count(row =>
            {
                var value = FirstString(row, statusProperties);
                return statuses.Any(status => string.Equals(
                    value, status, StringComparison.OrdinalIgnoreCase));
            });
        }

        private static object Card(string heading, object[] kpis) =>
            new { available = true, heading, kpis };

        private static object Kpi(string label, string value) => new { label, value };

        private static string FormatDays(decimal? value) => value.HasValue ? value.Value.ToString("0.##") + " days" : "—";
        private static string FormatCount(decimal? value) => value.HasValue ? value.Value.ToString("0.##") : "—";
        private static string FormatMoney(decimal? value) => value.HasValue ? "₹" + value.Value.ToString("N2", System.Globalization.CultureInfo.InvariantCulture) : "—";
        private static string FormatPercent(decimal? value) => value.HasValue ? value.Value.ToString("0.##") + "%" : "—";

        private static decimal? NullableDecimal(JsonElement element, params string[] names)
        {
            foreach (var name in names)
            {
                var value = Property(element, name);
                if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number)) return number;
                if (value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(),
                    System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out number)) return number;
            }
            return null;
        }

        private static int CountDistinct(JsonElement rows, params string[] names)
        {
            if (rows.ValueKind != JsonValueKind.Array) return 0;
            return rows.EnumerateArray().Select(row => names.Select(n => Property(row, n))
                .FirstOrDefault(v => v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())))
                .Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!)
                .Distinct(StringComparer.OrdinalIgnoreCase).Count();
        }

        private static object UnavailableCard(string primary, string secondary) =>
            new { available = false, primary, secondary };

        private static JsonElement Property(JsonElement element, string name)
        {
            return TryProperty(element, name, out var value) ? value : default;
        }

        private static bool TryProperty(JsonElement element, string name, out JsonElement value)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                    if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                    { value = property.Value; return true; }
            }
            value = default;
            return false;
        }


        private static int CountByStatus(JsonElement rows, string status)
        {
            if (rows.ValueKind != JsonValueKind.Array) return 0;
            return rows.EnumerateArray().Count(row =>
                string.Equals(Property(row, "status").ToString(), status, StringComparison.OrdinalIgnoreCase));
        }

        private static int ArrayCount(JsonElement rows) =>
            rows.ValueKind == JsonValueKind.Array ? rows.GetArrayLength() : 0;

        private static JsonElement FirstArray(JsonElement root, params string[] names)
        {
            foreach (var name in names)
            {
                var value = Property(root, name);
                if (value.ValueKind == JsonValueKind.Array) return value;
            }
            return default;
        }

        public IActionResult Privacy() => View();

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }


        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> OrganisationChartData(
            string? client,
            CancellationToken cancellationToken)
        {
            if (!TryResolveEmployee(client, out var employeeId, out var error))
                return error!;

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
                    $"api/employee-organisation-chart/{employeeId}");

                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);

                using var response = await api.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);

                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unable to load organisation chart for employee {EmployeeId}.",
                    employeeId);

                return StatusCode(
                    (int)HttpStatusCode.BadGateway,
                    new
                    {
                        success = false,
                        message = "Organisation chart service is currently unavailable."
                    });
            }
        }

    }
}
