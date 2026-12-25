namespace YuTie.Core
{
    public enum CommitErrorKind
    {
        None,
        Hotkey,
        General
    }

    /// <summary>
    /// Result returned by a modal dialog's persistence/registration callback.
    /// </summary>
    public sealed class CommitResult
    {
        public bool Success { get; private set; }
        public CommitErrorKind Kind { get; private set; }
        public string Message { get; private set; }

        private CommitResult(bool success, CommitErrorKind kind, string message)
        {
            Success = success;
            Kind = kind;
            Message = message;
        }

        public static CommitResult Ok()
        {
            return new CommitResult(true, CommitErrorKind.None, null);
        }

        public static CommitResult FailHotkey(string message)
        {
            return new CommitResult(false, CommitErrorKind.Hotkey, message);
        }

        public static CommitResult FailGeneral(string message)
        {
            return new CommitResult(false, CommitErrorKind.General, message);
        }
    }
}
