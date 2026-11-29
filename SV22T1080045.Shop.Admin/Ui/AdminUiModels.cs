using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.Models;

namespace SV22T1080045.Shop.Admin.Ui
{
    /// <summary>
    /// Model cho các component UI admin dùng chung (Views/Shared/Admin/).
    /// Body/Actions/Fields/Rows là Razor template: khai báo trong view bằng
    /// <c>Func&lt;dynamic, object&gt; body = @&lt;div&gt;...&lt;/div&gt;;</c>
    /// </summary>
    public class AdminCrumb
    {
        public string Title { get; set; } = "";
        public string? Url { get; set; }
    }

    public class AdminPageHeaderModel
    {
        /// <summary>Eyebrow nhỏ viết hoa phía trên tiêu đề (vd "Trầm Hương Shop · Tổng quan").</summary>
        public string? Eyebrow { get; set; }
        public string Title { get; set; } = "";
        public string? Description { get; set; }
        public List<AdminCrumb>? Breadcrumbs { get; set; }
        public Func<dynamic, object>? Actions { get; set; }
    }

    public class AdminKpiModel
    {
        public string Label { get; set; } = "";
        public string Value { get; set; } = "";
        /// <summary>Dòng mô tả nhỏ dưới giá trị (hiển thị khi không có TrendText).</summary>
        public string? Note { get; set; }
        public string? TrendText { get; set; }
        /// <summary>"up" | "down" — quyết định màu và mũi tên xu hướng.</summary>
        public string? TrendDirection { get; set; }
        /// <summary>Chuỗi số liệu cho sparkline góc phải (tự chuẩn hóa, không cần chuẩn bị trước).</summary>
        public IReadOnlyList<decimal>? Spark { get; set; }
        public string? Url { get; set; }
        public string UrlText { get; set; } = "Xem chi tiết";
        /// <summary>Số cột chiếm trong lưới KPI (1 hoặc 2). Mặc định 1.</summary>
        public int Span { get; set; } = 1;
    }

    public class AdminCardModel
    {
        public string? Title { get; set; }
        public string? Icon { get; set; }
        public string? Description { get; set; }
        public Func<dynamic, object>? Actions { get; set; }
        public Func<dynamic, object>? Body { get; set; }
        /// <summary>Pad mặc định cho body; false = body sát mép (dùng cho bảng full-width).</summary>
        public bool FlushBody { get; set; }
        public string? Footer { get; set; }
    }

    public class AdminTableModel
    {
        public List<string> Headers { get; set; } = new();
        /// <summary>Cột căn phải (số tiền, số lượng) theo từng vị trí. Ưu tiên hơn LastColumnNumeric.</summary>
        public List<bool>? NumericColumns { get; set; }
        /// <summary>Mặc định true: chỉ cột cuối căn phải khi không chỉ định NumericColumns.</summary>
        public bool LastColumnNumeric { get; set; } = true;
        /// <summary>Template trả về các &lt;tr&gt;…&lt;/tr&gt;.</summary>
        public Func<dynamic, object>? Rows { get; set; }
    }

    public class AdminEmptyModel
    {
        /// <summary>Tên icon Lucide (xem Views/Shared/Admin/_Icon.cshtml).</summary>
        public string Icon { get; set; } = "inbox";
        public string Title { get; set; } = "Chưa có dữ liệu";
        public string? Message { get; set; }
    }

    /// <summary>neutral | success | warning | danger | info | accent</summary>
    public class AdminBadgeModel
    {
        public string Label { get; set; } = "";
        public string Tone { get; set; } = "neutral";
    }

    /// <summary>
    /// Trạng thái kỳ báo cáo cho _PeriodSwitcher.
    /// View: "year" | "quarter" | "month" | "day" — cấp bộ chọn đang hiển thị.
    /// </summary>
    public class AdminPeriodModel
    {
        public string Controller { get; set; } = "";
        public string Action { get; set; } = "";
        public int Year { get; set; }
        public int? Quarter { get; set; }
        public int? Month { get; set; }
        public int? Day { get; set; }
        /// <summary>Cấp đang chọn (sâu nhất có giá trị). Mặc định suy ra từ tham số.</summary>
        public string? View { get; set; }
        public IReadOnlyList<int> AvailableYears { get; set; } = new List<int>();
        public string CardTitle { get; set; } = "Bộ điều khiển kỳ báo cáo";
        public string CardDescription { get; set; } = "Chọn năm, quý, tháng hoặc ngày để xem số liệu tương ứng.";
        /// <summary>Chế độ gọn một hàng (dùng cho Tổng quan): cùng tham số, cùng link,
        /// chỉ khác trình bày — lưới chọn nằm trong &lt;details&gt; gập được.</summary>
        public bool Compact { get; set; }
    }

    public class AdminFilterBarModel
    {
        public string Action { get; set; } = "";
        /// <summary>Template các trường filter (select/input).</summary>
        public Func<dynamic, object>? Fields { get; set; }
        public string SubmitText { get; set; } = "Lọc";
        public string? ResetUrl { get; set; }
    }

    /// <summary>
    /// Map trạng thái nghiệp vụ → nhãn + tone badge. Một nơi duy nhất;
    /// thêm loại trạng thái mới vào đây, không rải switch trong view.
    /// </summary>
    public static class AdminBadge
    {
        public static AdminBadgeModel OrderStatus(int status)
        {
            var tone = status switch
            {
                OrderStatuses.Pending => "warning",
                OrderStatuses.Preparing => "info",
                OrderStatuses.Delivering => "info",
                OrderStatuses.Completed => "success",
                OrderStatuses.Cancelled => "danger",
                _ => "neutral"
            };
            return new AdminBadgeModel { Label = OrderStatusLabels.GetStatusText(status), Tone = tone };
        }

        public static AdminBadgeModel PaymentStatus(int paymentStatus)
        {
            var (label, tone) = paymentStatus switch
            {
                OrderPaymentStatuses.Paid => (OrderStatusLabels.GetPaymentStatusText(paymentStatus), "success"),
                OrderPaymentStatuses.Failed => (OrderStatusLabels.GetPaymentStatusText(paymentStatus), "danger"),
                OrderPaymentStatuses.PartiallyPaid => (OrderStatusLabels.GetPaymentStatusText(paymentStatus), "warning"),
                OrderPaymentStatuses.PendingVerification => (OrderStatusLabels.GetPaymentStatusText(paymentStatus), "info"),
                _ => (OrderStatusLabels.GetPaymentStatusText(paymentStatus), "neutral")
            };
            return new AdminBadgeModel { Label = label, Tone = tone };
        }

        public static AdminBadgeModel Of(string label, string tone = "neutral") =>
            new() { Label = label, Tone = tone };
    }
}
