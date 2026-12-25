namespace SmartPackageHub.Common.Services.Messaging
{
    /// <summary>Canonical transactional SMS body + DLT variable payload.</summary>
    public readonly record struct TransactionalSmsCopy(
        string TemplateKey,
        string Body,
        string DltVariableValues);
}
