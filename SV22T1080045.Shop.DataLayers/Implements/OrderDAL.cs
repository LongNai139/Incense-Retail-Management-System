using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    public class OrderDAL : IOrderDAL
    {
        private readonly ShopDbContext _context;

        public OrderDAL(ShopDbContext context)
        {
            _context = context;
        }

        public int AddOrder(Order data)
        {
            _context.Orders.Add(data);
            _context.SaveChanges();
            return data.Id;
        }

        public void AddOrderDetail(OrderDetail data)
        {
            _context.OrderDetails.Add(data);
            _context.SaveChanges();
        }

        public void AddOrderDetails(IEnumerable<OrderDetail> data)
        {
            _context.OrderDetails.AddRange(data);
            _context.SaveChanges();
        }

        public Order? GetOrder(int orderID)
        {
            return _context.Orders
                .FirstOrDefault(o => o.Id == orderID);
        }

        public List<Order> GetList(int customerId)
        {
            return _context.Orders
                .Where(o => o.CustomerId == customerId)
                .OrderByDescending(o => o.OrderDate)
                .ToList();
        }

        public List<OrderDetail> GetOrderDetails(int orderID)
        {
            return _context.OrderDetails
                .Include(d => d.Product)
                .Where(d => d.OrderId == orderID)
                .ToList();
        }

        public bool UpdatePaymentResult(
            int orderID,
            int paymentStatus,
            string? transactionNo,
            string? bankCode,
            string? responseCode,
            DateTime? paidAt,
            decimal? receivedAmount = null)
        {
            if (paymentStatus is not (1 or 2))
                return false;

            // Chỉ cập nhật đơn CHƯA paid: giao dịch thành công đầu tiên được bảo vệ —
            // callback lặp (IPN/Return/MoMo) không ghi đè TransactionNo/PaidAt,
            // callback thất bại không ghi đè paid, và giao dịch thứ hai khác không được
            // âm thầm chấp nhận (trả false → caller xử lý như lỗi cần đối soát).
            return _context.Orders
                .Where(o => o.Id == orderID && o.PaymentStatus != OrderPaymentStatuses.Paid)
                .ExecuteUpdate(setters => setters
                    .SetProperty(o => o.PaymentStatus, paymentStatus)
                    .SetProperty(o => o.PaymentTransactionNo, transactionNo)
                    .SetProperty(o => o.PaymentBankCode, bankCode)
                    .SetProperty(o => o.PaymentResponseCode, responseCode)
                    .SetProperty(o => o.PaidAt, paidAt)
                    .SetProperty(o => o.PaymentReceivedAmount, receivedAmount)) > 0;
        }
    }
}
