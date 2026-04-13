namespace LegacyRenewalApp
{
    public interface IDiscountCalculator
    {
        (decimal DiscountAmount, string Notes) CalculateDiscount(
            Customer customer, 
            SubscriptionPlan plan, 
            decimal baseAmount, 
            int seatCount, 
            bool useLoyaltyPoints);
    }
}