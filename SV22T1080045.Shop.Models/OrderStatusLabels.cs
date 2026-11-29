using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Models
{
    public static class OrderStatusLabels
    {
        public static string GetStatusText(int status) => status switch
        {
            OrderStatuses.Pending => "Chờ xử lý",
            OrderStatuses.Preparing => "Đang chuẩn bị",
            OrderStatuses.Delivering => "Đang giao",
            OrderStatuses.Completed => "Hoàn thành",
            OrderStatuses.Cancelled => "Đã hủy",
            _ => "Khác"
        };

        public static string GetPaymentStatusText(int paymentStatus) => paymentStatus switch
        {
            OrderPaymentStatuses.Paid => "Đã thanh toán",
            OrderPaymentStatuses.Failed => "Thanh toán thất bại",
            OrderPaymentStatuses.PartiallyPaid => "Đã thanh toán một phần",
            OrderPaymentStatuses.PendingVerification => "Chờ xác minh thanh toán",
            _ => "Chưa thanh toán"
        };

        public static string GetPaymentMethodText(int paymentMethod) => paymentMethod switch
        {
            OrderPaymentMethods.VnPay => "VNPay",
            OrderPaymentMethods.MoMo => "MoMo",
            OrderPaymentMethods.QrTransfer => "Chuyển khoản QR",
            OrderPaymentMethods.Partner => "Đối tác (bán sỉ)",
            _ => "Thanh toán khi nhận hàng (COD)"
        };

        public static string FormatOrderCode(int orderId) => $"TH{orderId:D6}";

        /// <summary>Thứ tự bước hiển thị trên timeline (giống app sàn TMĐT).</summary>
        public static IReadOnlyList<(int StatusValue, string Label)> TimelineSteps { get; } =
        [
            (OrderStatuses.Pending, "Đơn đã đặt"),
            (OrderStatuses.Pending, "Chờ cửa hàng xác nhận"),
            (OrderStatuses.Preparing, "Đang chuẩn bị hàng"),
            (OrderStatuses.Delivering, "Đang giao hàng"),
            (OrderStatuses.Completed, "Giao thành công")
        ];

        public static string GetTimelineState(int orderStatus, int stepIndex)
        {
            if (stepIndex == 0)
                return "done";

            if (orderStatus == OrderStatuses.Cancelled)
                return "cancelled";

            if (orderStatus >= OrderStatuses.Completed)
                return "done";

            var requiredStatus = stepIndex;
            if (orderStatus > requiredStatus)
                return "done";
            if (orderStatus == requiredStatus)
                return "active";

            return "pending";
        }

        public static IReadOnlyList<OrderTimelineStepViewModel> BuildTimeline(int orderStatus)
        {
            var steps = TimelineSteps;
            var result = new List<OrderTimelineStepViewModel>(steps.Count);

            for (var i = 0; i < steps.Count; i++)
            {
                var label = steps[i].Label;
                if (orderStatus == OrderStatuses.Cancelled && i == steps.Count - 1)
                    label = "Đơn đã hủy";

                result.Add(new OrderTimelineStepViewModel
                {
                    Label = label,
                    State = GetTimelineState(orderStatus, i)
                });
            }

            return result;
        }
    }

    public class OrderTimelineStepViewModel
    {
        public string Label { get; set; } = "";
        public string State { get; set; } = "pending";
    }
}
