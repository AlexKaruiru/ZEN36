namespace Zen36.SharedKernel.Auditing;

/// <summary>A secret (key, PIN, or its hash): the audit log says that the record changed, never what this was.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotLoggedAttribute : Attribute;
