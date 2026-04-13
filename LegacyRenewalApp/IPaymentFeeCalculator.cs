namespace LegacyRenewalApp;

public interface IPaymentFeeCalculator
{
    (decimal Fee, string Notes) CalculatePaymentFee(
        string normalizedPaymentMethod, 
        decimal subtotalAfterDiscount, 
        decimal supportFee);
}