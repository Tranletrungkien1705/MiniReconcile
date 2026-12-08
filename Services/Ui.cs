using MiniReconcile.Models;

namespace MiniReconcile.Services;

public static class Ui
{
    public static string Money(decimal v) => v.ToString("N0") + "đ";

    public static (string text, string css) Stmt(StatementStatus s) => s switch
    {
        StatementStatus.Draft     => ("Nháp", "secondary"),
        StatementStatus.Sent      => ("Đã gửi", "info"),
        StatementStatus.Confirmed => ("Đã xác nhận", "success"),
        StatementStatus.Disputed  => ("Khiếu nại", "danger"),
        StatementStatus.Closed    => ("Đã chốt", "dark"),
        _ => (s.ToString(), "secondary")
    };

    public static (string text, string css) Match(ThreeWayMatchStatus s) => s switch
    {
        ThreeWayMatchStatus.Unmatched            => ("Chưa khớp", "secondary"),
        ThreeWayMatchStatus.AutoMatched          => ("Khớp tự động", "success"),
        ThreeWayMatchStatus.MatchedWithTolerance => ("Khớp kèm dung sai", "info"),
        ThreeWayMatchStatus.ManualMatched        => ("Khớp thủ công", "primary"),
        ThreeWayMatchStatus.Disputed             => ("Lệch / Tranh chấp", "danger"),
        _ => (s.ToString(), "secondary")
    };

    public static (string text, string css) Dispute(DisputeStatus s) => s switch
    {
        DisputeStatus.Unmatched     => ("Chưa khớp (Unmatched)", "secondary"),
        DisputeStatus.Investigating => ("Đang điều tra", "info"),
        DisputeStatus.Disputed      => ("Đang khiếu nại", "warning"),
        DisputeStatus.Resolved      => ("Đã giải quyết", "success"),
        DisputeStatus.WriteOff      => ("Xử lý xóa lệch (Write-off)", "dark"),
        _ => (s.ToString(), "secondary")
    };

    public static string Ledger(LedgerType t) => t == LedgerType.Debit ? "Ghi nợ" : "Thanh toán";
    public static string LedgerCss(LedgerType t) => t == LedgerType.Debit ? "text-danger" : "text-success";
}
