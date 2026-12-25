using System;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
 [Authorize(Roles = "Global Administrator")]
 public sealed class WeeklyOffListMasterDataManagementController : Controller
 {
  private readonly IConfiguration _configuration; private readonly IHttpClientFactory _httpClientFactory; private readonly ILogger<WeeklyOffListMasterDataManagementController> _logger;
  public WeeklyOffListMasterDataManagementController(IConfiguration configuration, IHttpClientFactory httpClientFactory, ILogger<WeeklyOffListMasterDataManagementController> logger) { _configuration=configuration; _httpClientFactory=httpClientFactory; _logger=logger; }
  [HttpGet] public IActionResult WeeklyOffList(string? client) { if(!TenantRouteHelper.TryResolve(client,_configuration,out var slug,out var redirect)) return NotFound(); if(redirect) return RedirectToAction(nameof(WeeklyOffList),new { client=slug }); ViewBag.ClientSlug=slug; ViewBag.EmployeeName=User.Identity?.Name ?? "Employee"; return View("~/Views/MasterDataManagement/WeeklyOffList.cshtml"); }
  [HttpGet] public Task<IActionResult> WeeklyOffListData(string? client,CancellationToken ct) => ForwardAsync(HttpMethod.Get,"weekly-offs",null,client,ct);
  [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> CreateWeeklyOff(string? client,[FromBody] JsonElement input,CancellationToken ct) => ForwardAsync(HttpMethod.Post,"weekly-offs/create",input,client,ct);
  [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> UpdateWeeklyOff(string? client,[FromBody] JsonElement input,CancellationToken ct) => ForwardAsync(HttpMethod.Post,"weekly-offs/update",input,client,ct);
  [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> SetWeeklyOffStatus(string? client,[FromBody] JsonElement input,CancellationToken ct) => ForwardAsync(HttpMethod.Post,"weekly-offs/status",input,client,ct);
  [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> DeleteWeeklyOff(string? client,[FromBody] JsonElement input,CancellationToken ct) => ForwardAsync(HttpMethod.Post,"weekly-offs/delete",input,client,ct);
  private async Task<IActionResult> ForwardAsync(HttpMethod method,string operation,JsonElement? input,string? client,CancellationToken ct) {
   if(!TenantRouteHelper.TryResolve(client,_configuration,out _,out var redirect)) return NotFound(); if(redirect) return BadRequest(new { success=false,message="Use the canonical tenant URL and retry." });
   if(!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out int employeeId)||employeeId<=0) return Challenge(); var key=_configuration["IntegrationService:ProfileApiKey"]; if(string.IsNullOrWhiteSpace(key)) return StatusCode(500,new { success=false,message="IntegrationService:ProfileApiKey is not configured." });
   try { var api=_httpClientFactory.CreateClient("IntegrationService"); using var request=new HttpRequestMessage(method,$"api/weekly-off-master-data/{operation}/{employeeId}"); request.Headers.Add("X-StaffSync-Profile-Key",key); if(input.HasValue) request.Content=new StringContent(input.Value.GetRawText(),Encoding.UTF8,"application/json"); using var response=await api.SendAsync(request,HttpCompletionOption.ResponseContentRead,ct); var body=await response.Content.ReadAsStringAsync(ct); return new ContentResult { StatusCode=(int)response.StatusCode,ContentType="application/json; charset=utf-8",Content=string.IsNullOrWhiteSpace(body)?"{}":body }; }
   catch(OperationCanceledException) when(ct.IsCancellationRequested) { throw; } catch(Exception ex) { _logger.LogError(ex,"Weekly Off master-data request failed for administrator {EmployeeId}.",employeeId); return StatusCode((int)HttpStatusCode.BadGateway,new { success=false,message="Weekly Off information service is currently unavailable. Please try again." }); }
  }
 }
}
