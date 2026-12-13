using System.Globalization;
using System.Net;
using System.Text;
using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Template email thông báo Partner — Phase 8.
    /// Tiếng Việt, HTML table đơn giản tương thích email client, không JS,
    /// mọi dữ liệu người dùng nhập đều được HtmlEncode.
    /// </summary>
    internal static class PartnerEmailTemplate
    {
        private static readonly CultureInfo VndCulture = CultureInfo.GetCultureInfo("vi-VN");

        public static string EventLabel(string eventType) => eventType switch
        {
            PartnerEmailEventTypes.InvoiceConfirmed => "Hóa đơn được xác nhận",
            PartnerEmailEventTypes.InvoiceCancelled => "Hóa đơn bị hủy",
            PartnerEmailEventTypes.PaymentConfirmed => "Phiếu thu được xác nhận",
            PartnerEmailEventTypes.PaymentRejected => "Phiếu thu bị từ chối",
            PartnerEmailEventTypes.PaymentVoided => "Phiếu thu bị hủy",
            PartnerEmailEventTypes.ReturnApproved => "Yêu cầu trả hàng được duyệt",
            PartnerEmailEventTypes.ReturnRejected => "Yêu cầu trả hàng bị từ chối",
            PartnerEmailEventTypes.ReturnReceived => "Hàng trả đã được tiếp nhận",
            PartnerEmailEventTypes.RefundApproved => "Yêu cầu hoàn tiền được duyệt",
            PartnerEmailEventTypes.RefundSucceeded => "Hoàn tiền thành công",
            PartnerEmailEventTypes.RefundFailed => "Hoàn tiền thất bại",
            PartnerEmailEventTypes.BankConfirmed => "Giao dịch ngân hàng đã đối soát",
            _ => eventType
        };

        /// <summary>Tiêu đề email: [Trầm Hương] {sự kiện} — {mã}.</summary>
        public static string Subject(string eventType, PartnerEmailPayload p, string partnerCode) =>
            $"[Trầm Hương] {EventLabel(eventType)} — {p.EntityCode}";

        public static string RenderHtml(string eventType, PartnerEmailPayload p,
            string partnerCode, string partnerName, string? detailUrl)
        {
            var sb = new StringBuilder();
            sb.Append("""
                <!DOCTYPE html><html><body style="margin:0;padding:0;background:#f4f4f5;font-family:Arial,Helvetica,sans-serif;">
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f4f4f5;padding:24px 0;">
                <tr><td align="center">
                <table role="presentation" width="600" cellpadding="0" cellspacing="0" style="background:#ffffff;border:1px solid #e4e4e7;border-radius:8px;max-width:600px;width:100%;">
                <tr><td style="padding:20px 28px;border-bottom:2px solid #7c3aed;">
                  <div style="font-size:18px;font-weight:bold;color:#18181b;">Trầm Hương Shop</div>
                  <div style="font-size:12px;color:#71717a;">Thông báo đối tác</div>
                </td></tr>
                <tr><td style="padding:24px 28px;">
                  <h2 style="margin:0 0 12px;font-size:17px;color:#18181b;">
                """);
            sb.Append(WebUtility.HtmlEncode(EventLabel(eventType)));
            sb.Append("</h2><p style=\"margin:0 0 16px;color:#3f3f46;font-size:14px;\">Xin chào ");
            sb.Append(WebUtility.HtmlEncode(partnerName));
            sb.Append(" (mã <strong>");
            sb.Append(WebUtility.HtmlEncode(partnerCode));
            sb.Append("</strong>),</p><p style=\"margin:0 0 16px;color:#3f3f46;font-size:14px;\">");
            sb.Append(WebUtility.HtmlEncode(BodyParagraph(eventType, p)));
            sb.Append("</p>");
            sb.Append(DetailTable(p));
            if (!string.IsNullOrWhiteSpace(p.Note))
            {
                sb.Append("<p style=\"margin:16px 0 0;color:#3f3f46;font-size:14px;\"><strong>Ghi chú:</strong> ");
                sb.Append(WebUtility.HtmlEncode(p.Note));
                sb.Append("</p>");
            }
            if (!string.IsNullOrWhiteSpace(detailUrl))
            {
                sb.Append("<p style=\"margin:20px 0 0;font-size:14px;\"><a href=\"");
                sb.Append(WebUtility.HtmlEncode(detailUrl));
                sb.Append("\" style=\"color:#6d28d9;\">Xem chi tiết trong hệ thống quản trị</a></p>");
            }
            sb.Append("""
                </td></tr>
                <tr><td style="padding:16px 28px;border-top:1px solid #e4e4e7;font-size:12px;color:#a1a1aa;">
                  Email tự động từ hệ thống Trầm Hương Shop — vui lòng không trả lời email này.
                </td></tr>
                </table></td></tr></table></body></html>
                """);
            return sb.ToString();
        }

        public static string RenderText(string eventType, PartnerEmailPayload p,
            string partnerCode, string partnerName)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Trầm Hương Shop — {EventLabel(eventType)}");
            sb.AppendLine($"Đối tác: {partnerName} ({partnerCode})");
            sb.AppendLine($"Mã: {p.EntityCode}");
            if (p.Amount.HasValue) sb.AppendLine($"Số tiền: {p.Amount.Value.ToString("N0", VndCulture)}đ");
            sb.AppendLine($"Thời gian: {p.EventDate:dd/MM/yyyy HH:mm}");
            sb.AppendLine($"Trạng thái: {p.StatusText}");
            if (!string.IsNullOrWhiteSpace(p.Note)) sb.AppendLine($"Ghi chú: {p.Note}");
            sb.AppendLine();
            sb.AppendLine("Email tự động — vui lòng không trả lời.");
            return sb.ToString();
        }

        private static string BodyParagraph(string eventType, PartnerEmailPayload p)
        {
            var amount = p.Amount.HasValue ? $"{p.Amount.Value.ToString("N0", VndCulture)}đ" : "—";
            return eventType switch
            {
                PartnerEmailEventTypes.InvoiceConfirmed =>
                    $"Hóa đơn {p.EntityCode} trị giá {amount} đã được xác nhận và ghi nhận công nợ.",
                PartnerEmailEventTypes.InvoiceCancelled =>
                    $"Hóa đơn {p.EntityCode} đã bị hủy.",
                PartnerEmailEventTypes.PaymentConfirmed =>
                    $"Phiếu thu {p.EntityCode} trị giá {amount} đã được xác nhận.",
                PartnerEmailEventTypes.PaymentRejected =>
                    $"Phiếu thu {p.EntityCode} trị giá {amount} đã bị từ chối.",
                PartnerEmailEventTypes.PaymentVoided =>
                    $"Phiếu thu {p.EntityCode} trị giá {amount} đã bị hủy.",
                PartnerEmailEventTypes.ReturnApproved =>
                    $"Yêu cầu trả hàng {p.EntityCode} đã được duyệt.",
                PartnerEmailEventTypes.ReturnRejected =>
                    $"Yêu cầu trả hàng {p.EntityCode} đã bị từ chối.",
                PartnerEmailEventTypes.ReturnReceived =>
                    $"Hàng của yêu cầu trả {p.EntityCode} đã được tiếp nhận và xác nhận.",
                PartnerEmailEventTypes.RefundApproved =>
                    $"Yêu cầu hoàn tiền {p.EntityCode} trị giá {amount} đã được duyệt.",
                PartnerEmailEventTypes.RefundSucceeded =>
                    $"Khoản hoàn tiền {p.EntityCode} trị giá {amount} đã được chuyển thành công.",
                PartnerEmailEventTypes.RefundFailed =>
                    $"Khoản hoàn tiền {p.EntityCode} trị giá {amount} đã thất bại.",
                PartnerEmailEventTypes.BankConfirmed =>
                    $"Giao dịch ngân hàng {p.EntityCode} trị giá {amount} đã được đối soát và ghi nhận phiếu thu.",
                _ => $"Sự kiện {p.EntityCode} đã được cập nhật: {p.StatusText}."
            };
        }

        private static string DetailTable(PartnerEmailPayload p)
        {
            string Row(string label, string value) =>
                $"<tr><td style=\"padding:6px 12px;border:1px solid #e4e4e7;background:#fafafa;font-size:13px;color:#52525b;width:140px;\">{WebUtility.HtmlEncode(label)}</td>" +
                $"<td style=\"padding:6px 12px;border:1px solid #e4e4e7;font-size:13px;color:#18181b;\">{value}</td></tr>";

            var sb = new StringBuilder();
            sb.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"border-collapse:collapse;margin-top:8px;\">");
            sb.Append(Row("Mã giao dịch", WebUtility.HtmlEncode(p.EntityCode)));
            if (p.Amount.HasValue)
                sb.Append(Row("Số tiền", WebUtility.HtmlEncode($"{p.Amount.Value.ToString("N0", VndCulture)}đ")));
            sb.Append(Row("Thời gian", WebUtility.HtmlEncode(p.EventDate.ToString("dd/MM/yyyy HH:mm"))));
            sb.Append(Row("Trạng thái", WebUtility.HtmlEncode(p.StatusText)));
            sb.Append("</table>");
            return sb.ToString();
        }
    }
}
