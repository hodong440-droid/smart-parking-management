namespace SmartParking.Services;

public static class DeploymentChecks
{
    public static IEnumerable<string> Missing(IConfiguration config, IHostEnvironment environment)
    {
        if (!environment.IsProduction()) yield return "ASPNETCORE_ENVIRONMENT=Production";
        if (string.IsNullOrWhiteSpace(config.GetConnectionString("DefaultConnection")))
            yield return "ConnectionStrings__DefaultConnection";
        if (string.IsNullOrWhiteSpace(config["AllowedHosts"]) || config["AllowedHosts"]!.Contains('*'))
            yield return "AllowedHosts";
        if (config.GetValue<bool>("Otp:DemoEnabled")) yield return "Otp__DemoEnabled=false";
        if (config.GetValue<bool>("Simulation:Enabled")) yield return "Simulation__Enabled=false";
        if (!SmsOtpSender.Configured(config)) yield return "Otp__Endpoint (HTTPS), Otp__Token";
        foreach (var name in new[] { "PhoneKey", "GateApiKey", "WebhookSecret" })
            if (string.IsNullOrWhiteSpace(config["Security:" + name])) yield return "Security__" + name;
        foreach (var name in new[] { "Recipient", "Sender" })
            if (FeedbackMail.Address(config["Feedback:" + name]) == null) yield return "Feedback__" + name;
        if (string.IsNullOrWhiteSpace(config["Feedback:AppPassword"])) yield return "Feedback__AppPassword";
    }
}
