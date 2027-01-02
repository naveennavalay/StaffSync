using System;
using System.Net;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    [Authorize(Roles = "Global Administrator")]
    public sealed class EmployeeManagementController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<EmployeeManagementController> _logger;

        public EmployeeManagementController(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<EmployeeManagementController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Index(string? client)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, "Tenant configuration is missing or invalid.");

            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect))
                return NotFound();

            if (redirect)
                return RedirectToAction(nameof(Index), new { client = clientSlug });

            ViewBag.ClientSlug = clientSlug;
            ViewBag.EmployeeName = User.Identity?.Name ?? "Employee";
            return View();
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> ActiveEmployees(string? client, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });

            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();

            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out int employeeId) || employeeId <= 0)
                return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"api/employee-management/active-employees/{employeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue
                {
                    NoCache = true,
                    NoStore = true
                };

                using var response = await api.SendAsync(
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
                _logger.LogError(ex,
                    "Unable to retrieve active employees for Global Administrator employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Employee information is currently unavailable. Please try again."
                });
            }
        }

        // Same-origin profile proxy. The target employee must belong to the
        // authenticated administrator's tenant-scoped active employee list.
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> EmployeeProfile(string? client, int employeeId, CancellationToken cancellationToken)
        {
            if (employeeId <= 0) return BadRequest(new { success = false, message = "A valid employee is required." });
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect)) return NotFound();
            if (redirect) return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0) return Challenge();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var listRequest = new HttpRequestMessage(HttpMethod.Get,
                    $"api/employee-management/active-employees/{adminEmployeeId}");
                listRequest.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                using var listResponse = await api.SendAsync(listRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (!listResponse.IsSuccessStatusCode)
                    return StatusCode((int)listResponse.StatusCode,
                        new { success = false, message = "Unable to validate the selected employee's organisation." });

                var listBody = await listResponse.Content.ReadAsStringAsync(cancellationToken);
                using var listJson = System.Text.Json.JsonDocument.Parse(listBody);
                if (!listJson.RootElement.TryGetProperty("items", out var items) ||
                    items.ValueKind != System.Text.Json.JsonValueKind.Array)
                    return StatusCode(502, new { success = false, message = "The employee list response is invalid." });

                bool belongsToTenant = items.EnumerateArray().Any(item =>
                    (item.TryGetProperty("EmpID", out var id) || item.TryGetProperty("empID", out id)) &&
                    id.TryGetInt32(out int value) && value == employeeId);
                if (!belongsToTenant) return NotFound();

                using var profileRequest = new HttpRequestMessage(HttpMethod.Get,
                    $"api/employee-profile/{employeeId}");
                profileRequest.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                using var profileResponse = await api.SendAsync(profileRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await profileResponse.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult
                {
                    StatusCode = (int)profileResponse.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to retrieve profile for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Employee profile information is currently unavailable." });
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEmployeeLeaves(
            string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();
            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();

            if (input.ValueKind != JsonValueKind.Object ||
                !input.TryGetProperty("employeeId", out var employeeIdElement) ||
                !employeeIdElement.TryGetInt32(out int employeeId) || employeeId <= 0)
                return BadRequest(new { success = false, message = "A valid employee is required." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");

                using var listRequest = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"api/employee-management/active-employees/{adminEmployeeId}");
                listRequest.Headers.Add("X-StaffSync-Profile-Key", apiKey);

                using var listResponse = await api.SendAsync(
                    listRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

                if (!listResponse.IsSuccessStatusCode)
                    return StatusCode((int)listResponse.StatusCode,
                        new { success = false, message = "Unable to validate the selected employee's organisation." });

                var listBody = await listResponse.Content.ReadAsStringAsync(cancellationToken);
                using var listJson = JsonDocument.Parse(listBody);

                if (!listJson.RootElement.TryGetProperty("items", out var items) ||
                    items.ValueKind != JsonValueKind.Array)
                    return StatusCode(502,
                        new { success = false, message = "The employee list response is invalid." });

                bool belongsToTenant = items.EnumerateArray().Any(item =>
                    (item.TryGetProperty("EmpID", out var id) ||
                     item.TryGetProperty("empID", out id)) &&
                    id.TryGetInt32(out int value) && value == employeeId);

                if (!belongsToTenant)
                    return NotFound();

                using var request = new HttpRequestMessage(
                    HttpMethod.Post, "api/employee-profile/save-leaves");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(
                    input.GetRawText(), Encoding.UTF8, "application/json");

                using var response = await api.SendAsync(
                    request, HttpCompletionOption.ResponseContentRead, cancellationToken);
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
                _logger.LogError(ex,
                    "Unable to save Leave Information for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Leave information could not be saved because the profile service is unavailable."
                });
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveProfessionalInformation(
            string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();
            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();

            if (input.ValueKind != JsonValueKind.Object ||
                !input.TryGetProperty("employeeId", out var employeeIdElement) ||
                !employeeIdElement.TryGetInt32(out int employeeId) || employeeId <= 0)
                return BadRequest(new { success = false, message = "A valid employee is required." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Post,
                    $"api/employee-professional-information/save/{adminEmployeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(input.GetRawText(), Encoding.UTF8, "application/json");
                using var response = await api.SendAsync(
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
                _logger.LogError(ex, "Unable to save professional information for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Professional information could not be saved because the profile service is unavailable." });
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateEmployee(
            string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });

            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();

            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();

            if (input.ValueKind != JsonValueKind.Object)
                return BadRequest(new { success = false, message = "Invalid employee information." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            // Employee creation writes several related records. Do not tie the
            // IntegrationService operation to the browser request-aborted token:
            // the browser/proxy can disconnect while the DAL inserts are running,
            // leaving the records saved but the success response lost.
            using var apiTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    $"api/employee-management/create/{adminEmployeeId}");

                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(input.GetRawText(), Encoding.UTF8, "application/json");

                // Buffer the complete response before returning it to MVC. This
                // avoids returning on headers and then losing the body during a
                // request-abort race while the IntegrationService is responding.
                using var response = await api.SendAsync(
                    request, HttpCompletionOption.ResponseContentRead, apiTimeout.Token);
                var body = await response.Content.ReadAsStringAsync(apiTimeout.Token);

                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException ex) when (apiTimeout.IsCancellationRequested)
            {
                _logger.LogError(ex, "IntegrationService timed out while creating an employee for administrator {EmployeeId}.", adminEmployeeId);
                return StatusCode((int)HttpStatusCode.GatewayTimeout, new
                {
                    success = false,
                    message = "Employee creation is taking longer than expected. Please refresh the employee list before trying again."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to create a new employee for administrator {EmployeeId}.", adminEmployeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Employee creation service is currently unavailable. Please refresh the employee list before trying again."
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveFamilyMember(
            string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();
            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();

            if (input.ValueKind != JsonValueKind.Object ||
                !input.TryGetProperty("employeeId", out var employeeIdElement) ||
                !employeeIdElement.TryGetInt32(out int employeeId) || employeeId <= 0)
                return BadRequest(new { success = false, message = "A valid employee is required." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Post, $"api/employee-management/family-member/{adminEmployeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(input.GetRawText(), Encoding.UTF8, "application/json");

                using var response = await api.SendAsync(
                    request, HttpCompletionOption.ResponseContentRead, cancellationToken);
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
                _logger.LogError(ex,
                    "Unable to save family member information for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Family member information could not be saved because the profile service is unavailable."
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePersonalInformation(
            string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();
            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();

            if (input.ValueKind != JsonValueKind.Object ||
                !input.TryGetProperty("employeeId", out var employeeIdElement) ||
                !employeeIdElement.TryGetInt32(out int employeeId) || employeeId <= 0)
                return BadRequest(new { success = false, message = "A valid employee is required." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Post,
                    $"api/employee-management/personal-information/{adminEmployeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(input.GetRawText(), Encoding.UTF8, "application/json");

                using var response = await api.SendAsync(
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
                _logger.LogError(ex, "Unable to save personal information for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Employee information could not be saved because the profile service is unavailable." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEmployeePhoto(
            string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();
            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();
            if (input.ValueKind != JsonValueKind.Object ||
                !input.TryGetProperty("employeeId", out var employeeIdElement) ||
                !employeeIdElement.TryGetInt32(out int employeeId) || employeeId <= 0)
                return BadRequest(new { success = false, message = "A valid employee is required." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Post, $"api/employee-photo/save/{adminEmployeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(input.GetRawText(), Encoding.UTF8, "application/json");
                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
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
                _logger.LogError(ex, "Unable to save photo for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Employee photo could not be saved because the profile service is unavailable." });
            }
        }


        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> EmployeeBankAccount(string? client, int employeeId, CancellationToken cancellationToken)
        {
            if (employeeId <= 0) return BadRequest(new { success = false, message = "A valid employee is required." });
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null) return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect)) return NotFound();
            if (redirect) return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });
            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0) return Challenge();
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey)) return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });
            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Get, $"api/employee-bank-account/{adminEmployeeId}/{employeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult { StatusCode = (int)response.StatusCode, ContentType = "application/json; charset=utf-8", Content = string.IsNullOrWhiteSpace(body) ? "{}" : body };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex) { _logger.LogError(ex, "Unable to retrieve bank account details for employee {EmployeeId}.", employeeId); return StatusCode((int)HttpStatusCode.BadGateway, new { success = false, message = "Bank information is currently unavailable." }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEmployeeBankAccount(string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null) return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect)) return NotFound();
            if (redirect) return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });
            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0) return Challenge();
            if (input.ValueKind != JsonValueKind.Object || !input.TryGetProperty("employeeId", out var empEl) || !empEl.TryGetInt32(out int employeeId) || employeeId <= 0) return BadRequest(new { success = false, message = "A valid employee is required." });
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey)) return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });
            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Post, $"api/employee-bank-account/save/{adminEmployeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(input.GetRawText(), Encoding.UTF8, "application/json");
                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult { StatusCode = (int)response.StatusCode, ContentType = "application/json; charset=utf-8", Content = string.IsNullOrWhiteSpace(body) ? "{}" : body };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex) { _logger.LogError(ex, "Unable to save bank account details for employee {EmployeeId}.", employeeId); return StatusCode((int)HttpStatusCode.BadGateway, new { success = false, message = "Bank account information could not be saved because the profile service is unavailable." }); }
        }


        // Salary Profile save proxy. The view posts to this MVC action, which
        // forwards the unchanged JSON payload to the IntegrationService endpoint.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEmployeeSalaryProfile(
            string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });

            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();

            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();

            if (input.ValueKind != JsonValueKind.Object ||
                !input.TryGetProperty("employeeId", out var employeeIdElement) ||
                !employeeIdElement.TryGetInt32(out int employeeId) || employeeId <= 0)
                return BadRequest(new { success = false, message = "A valid employee is required." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            // Salary Profile save writes multiple related records. Complete the
            // server-side operation even if the browser disconnects mid-request.
            using var apiTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    $"api/employee-salary-profile/save/{adminEmployeeId}");

                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(input.GetRawText(), Encoding.UTF8, "application/json");

                using var response = await api.SendAsync(
                    request, HttpCompletionOption.ResponseContentRead, apiTimeout.Token);
                var body = await response.Content.ReadAsStringAsync(apiTimeout.Token);

                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException ex) when (apiTimeout.IsCancellationRequested)
            {
                _logger.LogError(ex,
                    "IntegrationService timed out while saving Salary Profile for employee {EmployeeId}.",
                    employeeId);
                return StatusCode((int)HttpStatusCode.GatewayTimeout, new
                {
                    success = false,
                    message = "Salary Profile saving is taking longer than expected. Please verify the employee's Salary Profile before trying again."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to save Salary Profile for employee {EmployeeId}.",
                    employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Salary Profile could not be saved because the profile service is unavailable."
                });
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEmployeeStatutoryInformation(
            string? client, [FromBody] JsonElement input, CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();
            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();
            if (input.ValueKind != JsonValueKind.Object ||
                !input.TryGetProperty("employeeId", out var employeeIdElement) ||
                !employeeIdElement.TryGetInt32(out int employeeId) || employeeId <= 0)
                return BadRequest(new { success = false, message = "A valid employee is required." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Post,
                    $"api/employee-statutory-information/save/{adminEmployeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(input.GetRawText(), Encoding.UTF8, "application/json");
                using var response = await api.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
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
                _logger.LogError(ex, "Unable to save statutory information for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "Statutory information could not be saved because the profile service is unavailable." });
            }
        }

    }
}