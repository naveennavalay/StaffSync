using System;
using System.Collections;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Employee-scoped approval queue API for Advance, Asset and Reimbursement requests.
    /// Uses the same DAL and API-key trust boundary as EmployeeAdvanceController.
    /// </summary>
    [RoutePrefix("api/employee-approvals")]
    public sealed class EmployeeApprovalController : ApiController
    {
        private static readonly string[] ValidStatuses =
            { "Pending", "In Progress", "Approved", "Cancelled", "Rejected" };

        [HttpGet, Route("{employeeId:int}/pending")]
        public IHttpActionResult Pending(int employeeId)
        {
            if (!ValidateRequest(employeeId, out var clientId, out var error)) return error;
            try
            {
                var advance = new clsAdvanceTransaction();
                var assets = new clsAssetRegister();
                var reimbursement = new clsEmpReimbursRequestInfo();

                var firstAdvance = SafeList(advance.AdvanceFirstApprovalPendingList(clientId, employeeId));
                var secondAdvance = SafeList(advance.AdvanceSecondApprovalPendingList(clientId, employeeId));
                var firstAssets = SafeList(assets.FirstApprovalPendingAssetApprovalList(clientId, employeeId));
                var secondAssets = SafeList(assets.SecondApprovalPendingAssetApprovalList(clientId, employeeId));
                var firstReimb = SafeList(reimbursement.FirstApprovalPendingReimbursmentApprovalList(clientId, employeeId));
                var secondReimb = SafeList(reimbursement.SecondApprovalPendingReimbursmentApprovalList(clientId, employeeId));

                var payload = new
                {
                    success = true,
                    employeeId,
                    advanceRequests = DeduplicateByRequestId(
                        MapRows(firstAdvance, "advance", "First")
                            .Concat(MapRows(secondAdvance, "advance", "Second"))).ToList(),
                    assetRequests = MapRows(firstAssets, "asset", "First")
                        .Concat(MapRows(secondAssets, "asset", "Second")).ToList(),
                    reimbursementRequests = MapRows(firstReimb, "reimbursement", "First")
                        .Concat(MapRows(secondReimb, "reimbursement", "Second")).ToList()
                };
                // Build the response without Request.CreateResponse because this
                // IntegrationService project does not expose that extension method.
                var response = new System.Net.Http.HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new System.Net.Http.StringContent(
                        Newtonsoft.Json.JsonConvert.SerializeObject(payload),
                        System.Text.Encoding.UTF8,
                        "application/json")
                };

                response.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue
                {
                    NoCache = true,
                    NoStore = true,
                    MustRevalidate = true
                };
                response.Headers.Pragma.ParseAdd("no-cache");
                return ResponseMessage(response);
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Unable to load approval requests.",
                    detail = ex.Message
                });
            }
        }

        [HttpGet, Route("{employeeId:int}/count")]
        public IHttpActionResult Count(int employeeId)
        {
            if (!ValidateRequest(employeeId, out var clientId, out var error)) return error;
            try
            {
                var a = new clsAdvanceTransaction();
                var s = new clsAssetRegister();
                var r = new clsEmpReimbursRequestInfo();
                var firstAdvance = SafeList(a.AdvanceFirstApprovalPendingList(clientId, employeeId));
                var secondAdvance = SafeList(a.AdvanceSecondApprovalPendingList(clientId, employeeId));
                int advanceCount = DistinctRequestCount(firstAdvance, secondAdvance, "EmpAdvanceRequestID", "AdvanceRequestID");
                int assetCount = SafeList(s.FirstApprovalPendingAssetApprovalList(clientId, employeeId)).Count
                    + SafeList(s.SecondApprovalPendingAssetApprovalList(clientId, employeeId)).Count;
                int reimbursementCount = SafeList(r.FirstApprovalPendingReimbursmentApprovalList(clientId, employeeId)).Count
                    + SafeList(r.SecondApprovalPendingReimbursmentApprovalList(clientId, employeeId)).Count;
                return Ok(new { success = true, count = advanceCount + assetCount + reimbursementCount,
                    advanceCount, assetCount, reimbursementCount });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Unable to calculate approval count.", detail = ex.Message });
            }
        }


        [HttpPost, Route("{employeeId:int}/process")]
        public IHttpActionResult Process(int employeeId, ApprovalBatchRequest model)
        {
            if (!ValidateRequest(employeeId, out var clientId, out var error))
                return error;

            if (model == null || model.Items == null || model.Items.Count == 0)
                return BadRequest("Select at least one approval request.");

            // IMPORTANT:
            // Process ONLY rows having Approved status.
            // Ignore Pending, In Progress, Rejected and Cancelled rows.
            var approvedItems = model.Items
                .Where(x => x != null &&
                    string.Equals(x.Status, "Approved",
                        StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (approvedItems.Count == 0)
                return BadRequest("No approved requests available for processing.");

            if (approvedItems.Count > 100)
                return BadRequest("A maximum of 100 approved requests can be processed at once.");

            if (approvedItems.Any(x =>
                x.RequestId <= 0 ||
                !new[] { "advance", "asset", "reimbursement" }
                    .Contains(x.Category ?? "", StringComparer.OrdinalIgnoreCase)))
            {
                return BadRequest("One or more approved items contain an invalid category or request ID.");
            }

            if (approvedItems.GroupBy(x =>
                (x.Category ?? "").ToLowerInvariant() + ":" + x.RequestId)
                .Any(g => g.Count() > 1))
            {
                return BadRequest("Duplicate approved request items are not allowed.");
            }

            var results = new List<object>();

            try
            {
                // Process only Approved items and record the duration of each request.
                foreach (var item in approvedItems)
                {
                    var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                    System.Diagnostics.Trace.WriteLine(
                        "[APPROVAL START] Category: " + item.Category +
                        ", RequestID: " + item.RequestId +
                        ", EmployeeID: " + employeeId);

                    try
                    {
                        var result = ProcessOne(employeeId, clientId, item);

                        results.Add(new
                        {
                            item.Category,
                            item.RequestId,
                            success = result,
                            status = item.Status
                        });

                        stopwatch.Stop();
                        System.Diagnostics.Trace.WriteLine(
                            "[APPROVAL END] Category: " + item.Category +
                            ", RequestID: " + item.RequestId +
                            ", Success: " + result +
                            ", Duration: " + stopwatch.ElapsedMilliseconds + " ms");

                        if (!result)
                        {
                            return Content(HttpStatusCode.Conflict, new
                            {
                                success = false,
                                message = "An approved request could not be processed. Refresh the queue and verify its current approval stage.",
                                results
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        stopwatch.Stop();
                        System.Diagnostics.Trace.TraceError(
                            "[APPROVAL ERROR] Category: " + item.Category +
                            ", RequestID: " + item.RequestId +
                            ", Duration: " + stopwatch.ElapsedMilliseconds +
                            " ms. Error: " + ex);
                        throw;
                    }
                }

                return Ok(new
                {
                    success = true,
                    processed = results.Count,
                    results
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "[APPROVAL PROCESS FAILED] EmployeeID: " + employeeId +
                    ", ClientID: " + clientId +
                    ", Error: " + ex);

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Approval processing failed.",
                    detail = ex.Message,
                    results
                });
            }
        }


        private bool ProcessOne(int employeeId, int clientId, ApprovalUpdateItem item)
        {
            string category = item.Category.Trim().ToLowerInvariant();
            string status = ValidStatuses.First(x => x.Equals(item.Status, StringComparison.OrdinalIgnoreCase));
            DateTime today = DateTime.Today;

            if (category == "advance")
            {
                var dal = new clsAdvanceTransaction();
                var first = SafeList(dal.AdvanceFirstApprovalPendingList(clientId, employeeId));
                var second = SafeList(dal.AdvanceSecondApprovalPendingList(clientId, employeeId));
                var row = first.Cast<object>().FirstOrDefault(x => GetInt(x, "EmpAdvanceRequestID", "AdvanceRequestID") == item.RequestId);
                bool isFirst = row != null;
                if (row == null) row = second.Cast<object>().FirstOrDefault(x => GetInt(x, "EmpAdvanceRequestID", "AdvanceRequestID") == item.RequestId);
                if (row == null) return false;

                string code = GetString(row, "EmpAdvReqCode", "AdvanceRequestCode");
                int changed = isFirst
                    ? dal.UpdateFirstApproverStatus(item.RequestId, employeeId, status, today)
                    : dal.UpdateSecondApproverStatus(item.RequestId, employeeId, status, today);

                if (changed <= 0) return false;
                if (status == "Rejected" || status == "Cancelled")
                {
                    dal.InsertAdvanceTransaction(code, item.RequestId, today, 0, 0, 0, 0, "Cr",
                        "By Advance Request : \"" + code + "\" Rejection", 0);
                    dal.RejectOrCancleApproverStatus(item.RequestId, status, today);
                }
                else if (!isFirst && status == "Approved")
                {
                    DateTime requestDate = GetDate(row, "EmpAdvanceRequestDate") ?? today;
                    decimal amount = GetDecimal(row, "AdvanceAmount");
                    dal.InsertAdvanceTransaction(code, item.RequestId, requestDate,
                        0, amount, 0, amount, "Cr",
                        "By Advance Request : \"" + code + "\" Approval", 0);
                    WriteAudit(employeeId, item.RequestId,
                        "Advance Request : \"" + code + "\" has been approved and credited",
                        "AdvanceRequestStatusUpdate", clientId);
                }
                WriteAudit(employeeId, item.RequestId,
                    (isFirst ? "First" : "Second") + " Approver updated Advance Request \"" + code + "\" to \"" + status + "\"",
                    "AdvanceRequestStatusUpdate", clientId);
                return true;
            }

            if (category == "asset")
            {
                var assetDal = new clsAssetRegister();
                var assetInfo = new clsAssetsInfo();
                var first = SafeList(assetDal.FirstApprovalPendingAssetApprovalList(clientId, employeeId));
                var second = SafeList(assetDal.SecondApprovalPendingAssetApprovalList(clientId, employeeId));
                var row = first.Cast<object>().FirstOrDefault(x => GetInt(x, "AssetRequestID") == item.RequestId);
                bool isFirst = row != null;
                if (row == null) row = second.Cast<object>().FirstOrDefault(x => GetInt(x, "AssetRequestID") == item.RequestId);
                if (row == null) return false;

                string code = GetString(row, "AssetRequestCode");
                int changed = isFirst
                    ? assetInfo.UpdateAssetRequestFirstApprover(item.RequestId, status)
                    : assetInfo.UpdateAssetRequestSecondApprover(item.RequestId, status);
                if (changed <= 0) return false;

                // Desktop workflow issues inventory and creates employee allocation only
                // after second-level approval. Preserve those side effects here.
                if (!isFirst && status == "Approved")
                {
                    var associated = RunTimed(
                        "GetEmployeeAssetRequestInfoDetails",
                        item.RequestId,
                        () => assetDal.getEmployeeAssetRequestInfoDetails(item.RequestId))
                        ?? new List<ModelStaffSync.AssetsAssociatedWithRequest>();
                    var allocation = new clsEmpAssetAllocationInfo();
                    foreach (var requestedAsset in associated)
                    {
                        int assetId = requestedAsset.AssetID;
                        var selected = RunTimed(
                            "GetSelectedAssetInfo",
                            item.RequestId,
                            () => assetInfo.getSelectedAssetInfo(assetId));
                        var specific = RunTimed(
                            "GetSpecificAssetRegisterInfo",
                            item.RequestId,
                            () => assetDal.getSpecificAssetRegisterInfo(assetId, item.RequestId));
                        if (selected == null || specific == null) throw new InvalidOperationException("Asset inventory details are missing for request " + item.RequestId + ".");
                        decimal newBalance = selected.OutstandingQuantity - specific.CBalance;
                        int registerId = RunTimed(
                            "InsertAssetRegisterInfo",
                            item.RequestId,
                            () => assetDal.InsertAssetRegisterInfo(assetId, today,
                                selected.OutstandingQuantity, 0, specific.CBalance, newBalance,
                                "Dr", "To Asset Issue", item.RequestId));
                        if (registerId <= 0) throw new InvalidOperationException("Unable to create asset register transaction.");
                        int balanceUpdated = RunTimed(
                            "UpdateAssetRegisterBalanceInfo",
                            item.RequestId,
                            () => assetInfo.UpdateAssetRegisterBalanceInfo(assetId, newBalance));
                        if (balanceUpdated <= 0)
                            throw new InvalidOperationException("Unable to update asset inventory balance.");
                        
                        //int personalInfoId = GetInt(row, "PersonalInfoID");

                        // Get the employee who raised the asset request
                        int requesterEmpID = GetInt(row, "EmpID");

                        // Retrieve employee master information
                        var employeeMaster = RunTimed(
                            "GetEmpPersonalPersonalInfo",
                            item.RequestId,
                            () => new clsEmployeePersonalInfo().GetEmpPersonalPersonalInfo(requesterEmpID));

                        // Get PersonalInfoID from employee master
                        int personalInfoId = GetInt(employeeMaster, "PersonalInfoID");

                        if (personalInfoId <= 0)
                            throw new InvalidOperationException("Unable to retrieve PersonalInfoID for Employee ID: " + requesterEmpID);

                        string empCode = GetString(row, "EmpCode");
                        string empName = GetString(row, "EmpName");
                        RunTimedAction(
                            "InsertEmployeeAssetAllocationShortInformation",
                            item.RequestId,
                            () => allocation.InsertEmployeeAssetAllocationShortInformation(personalInfoId, assetId, today,
                                "Asset Request : \"" + code + "\" approved to issue \"" + selected.AssetName +
                                "\" to Employee Code : \"" + empCode + "\" and Employee Name : \"" + empName + "\"",
                                item.RequestId));
                    }
                }
                WriteAudit(employeeId, item.RequestId,
                    (isFirst ? "First" : "Second") + " Approver updated Asset Request \"" + code + "\" to \"" + status + "\"",
                    "AdvanceRequestStatusUpdate", clientId);
                return true;
            }

            {
                var dal = new clsEmpReimbursRequestInfo();
                var first = SafeList(dal.FirstApprovalPendingReimbursmentApprovalList(clientId, employeeId));
                var second = SafeList(dal.SecondApprovalPendingReimbursmentApprovalList(clientId, employeeId));
                var row = first.Cast<object>().FirstOrDefault(x => GetInt(x, "ReimbursRequestID") == item.RequestId);
                bool isFirst = row != null;
                if (row == null) row = second.Cast<object>().FirstOrDefault(x => GetInt(x, "ReimbursRequestID") == item.RequestId);
                if (row == null) return false;

                string code = GetString(row, "ReimbursRequestCode");
                int changed = isFirst
                    ? dal.UpdateReimbursmentRequestFirstApprover(item.RequestId, status)
                    : dal.UpdateReimbursmentRequestSecondApprover(item.RequestId, status);
                if (changed <= 0) return false;

                if (!isFirst && status == "Approved")
                {
                    DateTime requestDate = GetDate(row, "ReimbursRequestDate") ?? today;
                    string description = GetString(row, "ReimbursAproveComments1", "ReimbursRequestDescription");
                    decimal amount = GetDecimal(row, "ReimbursRequestAmount");
                    dal.InsertEmployeeReimbursmentRequestMasInfo(requestDate, description, "In Progress", true, false, item.RequestId);
                    dal.InsertEmployeeReimbursmentRequestDetailedInfo(item.RequestId, requestDate, 0, amount, 0, amount, "Cr", "By Reimbursment Request");
                }
                WriteAudit(employeeId, item.RequestId,
                    (isFirst ? "First" : "Second") + " Approver updated Reimbursement Request \"" + code + "\" to \"" + status + "\"",
                    "ReimbursRequestStatusRequestStatusUpdate", clientId);
                return true;
            }
        }

        // Diagnostic wrapper used to identify slow synchronous DAL calls.
        // It does not change the return value or exception behaviour of the operation.
        private T RunTimed<T>(string operation, int requestId, Func<T> action)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            System.Diagnostics.Trace.WriteLine(
                "[DAL START] " + operation + ", RequestID: " + requestId);

            try
            {
                return action();
            }
            finally
            {
                stopwatch.Stop();
                System.Diagnostics.Trace.WriteLine(
                    "[DAL END] " + operation + ", RequestID: " + requestId +
                    ", Duration: " + stopwatch.ElapsedMilliseconds + " ms");
            }
        }

        private void RunTimedAction(string operation, int requestId, Action action)
        {
            RunTimed(operation, requestId, () =>
            {
                action();
                return true;
            });
        }

        private void WriteAudit(int employeeId, int requestId, string description, string eventGroup, int clientId)
        {
            var employee = new clsEmployeeMaster().GetSelectedEmployeeInfo(employeeId);
            string employeeName = employee == null ? employeeId.ToString() : Convert.ToString(employee.EmpName);
            new clsAuditLog().InsertAuditLog(employeeId, requestId, description, "Update", employeeName, eventGroup, clientId);
        }

        private bool ValidateRequest(int employeeId, out int clientId, out IHttpActionResult error)
        {
            clientId = 0;
            error = null;
            if (employeeId <= 0) { error = BadRequest("A valid employee identity is required."); return false; }
            if (!IsTrustedWebStaffSyncRequest()) { error = Content(HttpStatusCode.Unauthorized, new { success = false, message = "The request is not authorised." }); return false; }
            try { clientId = new clsEmployeeMaster().GetEmployeeClientID(employeeId); }
            catch (Exception ex) { error = Content(HttpStatusCode.InternalServerError, new { success = false, message = "Unable to resolve employee's client.", detail = ex.Message }); return false; }
            if (clientId <= 0) { error = NotFound(); return false; }
            return true;
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string supplied = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (String.IsNullOrWhiteSpace(expected) || expected == "REPLACE_WITH_A_LONG_RANDOM_SECRET" || String.IsNullOrWhiteSpace(supplied))
                return false;
            byte[] a = Encoding.UTF8.GetBytes(expected), b = Encoding.UTF8.GetBytes(supplied);
            if (a.Length != b.Length) return false;
            int diff = 0; for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private static List<T> SafeList<T>(List<T> source) { return source ?? new List<T>(); }

        // A request may be returned by both approval-stage queries when the same
        // employee is assigned at both levels. Keep one row per request ID.
        // The first-stage list is concatenated first, so First takes precedence.
        private static IEnumerable<object> DeduplicateByRequestId(IEnumerable<object> rows)
        {
            var seen = new HashSet<int>();
            foreach (var row in rows)
            {
                int requestId = GetInt(row, "requestId");
                if (requestId > 0 && seen.Add(requestId))
                    yield return row;
            }
        }

        private static int DistinctRequestCount<T>(IEnumerable<T> first, IEnumerable<T> second, params string[] idProperties)
        {
            return first.Cast<object>().Concat(second.Cast<object>())
                .Select(row => GetInt(row, idProperties))
                .Where(id => id > 0)
                .Distinct()
                .Count();
        }

        private static IEnumerable<object> MapRows<T>(List<T> rows, string category, string stage)
        {
            foreach (var row in rows)
            {
                // These property names are taken from the actual WinForms approval
                // grids in frmAdvanceApprovalList.cs. Do not substitute generic
                // EmployeeCode/EmployeeName names: the DAL models expose the
                // category-specific names below.
                if (category == "advance")
                {
                    yield return new
                    {
                        category,
                        approvalStage = stage,
                        requestId = GetInt(row, "EmpAdvanceRequestID"),
                        employeeCode = GetString(row, "RequesterEmpCode"),
                        employeeName = GetString(row, "RequesterEmpName"),
                        designation = GetString(row, "RequesterDesignationTitle"),
                        department = GetString(row, "RequesterDepartmentTitle"),
                        requestCode = GetString(row, "EmpAdvReqCode"),
                        advanceType = GetString(row, "AdvanceTypeTitle"),
                        assetDescription = "",
                        reimbursementTitle = "",
                        requestDate = GetDate(row, "EmpAdvanceRequestDate"),
                        amount = GetDecimal(row, "AdvanceAmount"),
                        approverName = stage == "First"
                            ? GetString(row, "ApproverEmpName1")
                            : GetString(row, "ApproverEmpName2"),
                        status = stage == "First"
                            ? GetString(row, "ApproverRequestedToComments1")
                            : GetString(row, "RequestMovedToComments")
                    };
                }
                else if (category == "asset")
                {
                    yield return new
                    {
                        category,
                        approvalStage = stage,
                        requestId = GetInt(row, "AssetRequestID"),
                        assetRequestDetailId = GetInt(row, "AssetRequestDetailID"),
                        employeeCode = GetString(row, "EmpCode"),
                        employeeName = GetString(row, "EmpName"),
                        designation = GetString(row, "DesignationTitle"),
                        department = GetString(row, "DepartmentTitle"),
                        requestCode = GetString(row, "AssetRequestCode"),
                        advanceType = "",
                        assetCategoryName = GetString(row, "AssetCategoryName"),
                        assetCode = GetString(row, "AssetCode"),
                        assetName = GetString(row, "AssetName"),
                        assetDescription = GetString(row, "AssetRequestComments"),
                        reimbursementTitle = "",
                        requestDate = GetDate(row, "AssetRequestDate"),
                        amount = 0m,
                        approverName = stage == "First"
                            ? GetString(row, "ApproverEmpName1")
                            : GetString(row, "ApproverEmpName2"),
                        status = GetString(row, "RequestStatus", "AssetRequestStatus")
                    };
                }
                else
                {
                    yield return new
                    {
                        category,
                        approvalStage = stage,
                        requestId = GetInt(row, "ReimbursRequestID"),
                        employeeCode = GetString(row, "EmpCode"),
                        employeeName = GetString(row, "EmpName"),
                        designation = GetString(row, "DesignationTitle"),
                        department = GetString(row, "DepartmentTitle"),
                        requestCode = GetString(row, "ReimbursRequestCode"),
                        advanceType = "",
                        assetDescription = "",
                        reimbursementTitle = GetString(row, "ReimbTitle"),
                        requestDate = GetDate(row, "ReimbursRequestDate"),
                        amount = GetDecimal(row, "ReimbursRequestAmount"),
                        approverName = stage == "First"
                            ? GetString(row, "ReimbursAproveBy1")
                            : GetString(row, "ReimbursAproveBy2"),
                        status = GetString(row, "RequestStatus", "ReimbursAproveComments1")
                    };
                }
            }
        }

        private static object GetProperty(object item, params string[] names)
        {
            if (item == null) return null;
            var type = item.GetType();
            foreach (var name in names)
            {
                var property = type.GetProperty(name);
                if (property != null) return property.GetValue(item, null);
            }
            return null;
        }
        private static int GetInt(object item, params string[] names)
        { int n; return Int32.TryParse(Convert.ToString(GetProperty(item, names)), out n) ? n : 0; }
        private static decimal GetDecimal(object item, params string[] names)
        { decimal n; return Decimal.TryParse(Convert.ToString(GetProperty(item, names)), out n) ? n : 0m; }
        private static string GetString(object item, params string[] names)
        { return Convert.ToString(GetProperty(item, names)) ?? ""; }
        private static DateTime? GetDate(object item, params string[] names)
        { DateTime d; return DateTime.TryParse(Convert.ToString(GetProperty(item, names)), out d) ? (DateTime?)d : null; }
    }

    public sealed class ApprovalBatchRequest { public List<ApprovalUpdateItem> Items { get; set; } = new List<ApprovalUpdateItem>(); }
    public sealed class ApprovalUpdateItem
    {
        public string Category { get; set; }
        public int RequestId { get; set; }
        // Carries the selected child asset row. Asset persistence will use this
        // key in the follow-up detail-level processing change.
        public int AssetRequestDetailId { get; set; }
        public string Status { get; set; }
    }
}
