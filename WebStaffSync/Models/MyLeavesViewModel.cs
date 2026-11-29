using System;
using System.Collections.Generic;

namespace WebStaffSync.Models
{
    public sealed class MyLeavesViewModel
    {
        public decimal AvailableLeave { get; set; }
        public decimal TotalAllotted { get; set; }
        public decimal TotalUsed { get; set; }
        public decimal TotalBalance { get; set; }
        public string ErrorMessage { get; set; }
        public List<LeaveEntitlementRow> Entitlements { get; set; } = new List<LeaveEntitlementRow>();
        public List<LeaveHistoryRow> History { get; set; } = new List<LeaveHistoryRow>();
    }

    public sealed class LeaveEntitlementRow
    {
        public int LeaveTypeID { get; set; }
        public bool IsPaid { get; set; }
        public string LeaveType { get; set; }
        public decimal TotalLeaves { get; set; }
        public decimal UsedLeaves { get; set; }
        public decimal BalanceLeaves { get; set; }
    }

    public sealed class LeaveHistoryRow
    {
        public int LeaveTransactionId { get; set; }
        public string LeaveType { get; set; }
        public DateTime? LeaveFrom { get; set; }
        public DateTime? LeaveTo { get; set; }
        public decimal LeaveDuration { get; set; }
        public string LeaveMode { get; set; }
        public string Comments { get; set; }
        public string Status { get; set; }
        public bool Canceled { get; set; }
    }
}
