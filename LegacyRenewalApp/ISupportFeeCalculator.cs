namespace LegacyRenewalApp;

public interface ISupportFeeCalculator
{
    (decimal Fee, string Notes) CalculateSupportFee(bool includePremiumSupport, string normalizedPlanCode);
}