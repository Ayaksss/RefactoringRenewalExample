using System;

namespace LegacyRenewalApp
{
    public class SubscriptionRenewalService
    {
        private readonly ICustomerRepository customerRepository;
        private readonly ISubscriptionPlanRepository planRepository;
        private readonly IBillingGateway billingGateway;
        private readonly IDiscountCalculator discountCalculator;
        private readonly ISupportFeeCalculator supportFeeCalculator;
        private readonly IPaymentFeeCalculator paymentFeeCalculator;
        private readonly ITaxCalculator taxCalculator;

        public SubscriptionRenewalService(
            ICustomerRepository customerRepository, 
            ISubscriptionPlanRepository planRepository,
            IBillingGateway billingGateway,
            IDiscountCalculator discountCalculator,
            ISupportFeeCalculator supportFeeCalculator,
            IPaymentFeeCalculator paymentFeeCalculator,
            ITaxCalculator taxCalculator)
        {
            this.customerRepository = customerRepository;
            this.planRepository = planRepository;
            this.billingGateway = billingGateway;
            this.discountCalculator = discountCalculator;
            this.supportFeeCalculator = supportFeeCalculator;
            this.paymentFeeCalculator = paymentFeeCalculator;
            this.taxCalculator = taxCalculator;
        }

        public SubscriptionRenewalService() : this(
            new CustomerRepository(), 
            new SubscriptionPlanRepository(),
            new BillingGatewayAdapter(),
            new DiscountCalculator(),
            new SupportFeeCalculator(),
            new PaymentFeeCalculator(),
            new TaxCalculator())
        {
        }

        public RenewalInvoice CreateRenewalInvoice(
            int customerId,
            string planCode,
            int seatCount,
            string paymentMethod,
            bool includePremiumSupport,
            bool useLoyaltyPoints)
        {
            if (customerId <= 0) throw new ArgumentException("Customer id must be positive");
            if (string.IsNullOrWhiteSpace(planCode)) throw new ArgumentException("Plan code is required");
            if (seatCount <= 0) throw new ArgumentException("Seat count must be positive");
            if (string.IsNullOrWhiteSpace(paymentMethod)) throw new ArgumentException("Payment method is required");

            string normalizedPlanCode = planCode.Trim().ToUpperInvariant();
            string normalizedPaymentMethod = paymentMethod.Trim().ToUpperInvariant();

            var customer = this.customerRepository.GetById(customerId);
            var plan = this.planRepository.GetByCode(normalizedPlanCode);

            if (!customer.IsActive)
            {
                throw new InvalidOperationException("Inactive customers cannot renew subscriptions");
            }

            decimal baseAmount = (plan.MonthlyPricePerSeat * seatCount * 12m) + plan.SetupFee;

            var discountResult = this.discountCalculator.CalculateDiscount(
                customer, plan, baseAmount, seatCount, useLoyaltyPoints);
            
            decimal discountAmount = discountResult.DiscountAmount;
            string notes = discountResult.Notes;
            
            decimal subtotalAfterDiscount = baseAmount - discountAmount;

            var supportResult = this.supportFeeCalculator.CalculateSupportFee(
                includePremiumSupport, normalizedPlanCode);
            
            decimal supportFee = supportResult.Fee;
            notes += supportResult.Notes;

            var paymentResult = this.paymentFeeCalculator.CalculatePaymentFee(
                normalizedPaymentMethod, subtotalAfterDiscount, supportFee);
            
            decimal paymentFee = paymentResult.Fee;
            notes += paymentResult.Notes;

            decimal taxBase = subtotalAfterDiscount + supportFee + paymentFee;
            
            decimal taxAmount = this.taxCalculator.CalculateTax(customer.Country, taxBase);
            decimal finalAmount = taxBase + taxAmount;

            if (finalAmount < 500m)
            {
                finalAmount = 500m;
                notes += "minimum invoice amount applied; ";
            }

            var invoice = new RenewalInvoice
            {
                InvoiceNumber = $"INV-{DateTime.UtcNow:yyyyMMdd}-{customerId}-{normalizedPlanCode}",
                CustomerName = customer.FullName,
                PlanCode = normalizedPlanCode,
                PaymentMethod = normalizedPaymentMethod,
                SeatCount = seatCount,
                BaseAmount = Math.Round(baseAmount, 2, MidpointRounding.AwayFromZero),
                DiscountAmount = Math.Round(discountAmount, 2, MidpointRounding.AwayFromZero),
                SupportFee = Math.Round(supportFee, 2, MidpointRounding.AwayFromZero),
                PaymentFee = Math.Round(paymentFee, 2, MidpointRounding.AwayFromZero),
                TaxAmount = Math.Round(taxAmount, 2, MidpointRounding.AwayFromZero),
                FinalAmount = Math.Round(finalAmount, 2, MidpointRounding.AwayFromZero),
                Notes = notes.Trim(),
                GeneratedAt = DateTime.UtcNow
            };

            this.billingGateway.SaveInvoice(invoice);

            if (!string.IsNullOrWhiteSpace(customer.Email))
            {
                string subject = "Subscription renewal invoice";
                string body =
                    $"Hello {customer.FullName}, your renewal for plan {normalizedPlanCode} " +
                    $"has been prepared. Final amount: {invoice.FinalAmount:F2}.";

                this.billingGateway.SendEmail(customer.Email, subject, body);
            }

            return invoice;
        }
    }
}