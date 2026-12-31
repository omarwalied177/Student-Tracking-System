namespace StudentTrackingSystem.BLL.Domain
{
    /// <summary>
    /// Thrown when a school rule would be broken. The message is written for a person to read,
    /// and the controller turns it into a form error rather than a stack trace.
    /// </summary>
    public class DomainRuleException : Exception
    {
        public DomainRuleException(string message) : base(message) { }
    }
}
