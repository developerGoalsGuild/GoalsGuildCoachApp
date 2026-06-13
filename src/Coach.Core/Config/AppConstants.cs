namespace Coach.Core.Config;

public static class AppConstants
{
    public const string ProductionWebBaseUrl = "https://www.goalsguild.com";
    public const string ProductionLicenseValidateUrl = ProductionWebBaseUrl + "/api";
    public const string ProductionLicenseUpgradeUrl = ProductionWebBaseUrl + "/checkout";
    public const string ProductionTrialUrl = ProductionWebBaseUrl + "/trial";
    public const string LockFileName = "goalsguild-coach.lock";
    public const string LogFileName = "wingman.log";
}
