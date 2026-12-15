namespace StatuteCity.Core
{
    /// <summary>Failure reason. Code is a stable machine-readable identifier.</summary>
    public sealed class CoreError
    {
        public readonly string Code;
        public readonly string Message;

        public CoreError(string code, string message)
        {
            Code = code;
            Message = message;
        }

        public override string ToString()
        {
            return Code + ": " + Message;
        }
    }

    /// <summary>Error codes returned by the core. The bridge (S2) maps them to HTTP status codes.</summary>
    public static class ErrorCodes
    {
        public const string InvalidInput = "invalid_input";
        public const string RunEnded = "run_ended";
        public const string InvalidData = "invalid_data";
        public const string JsonParse = "json_parse";
        public const string Internal = "internal";
    }

    /// <summary>Success or failure without exceptions. The core never throws to callers.</summary>
    public readonly struct Result<T>
    {
        public readonly bool IsOk;
        public readonly T Value;
        public readonly CoreError Error;

        private Result(bool ok, T value, CoreError error)
        {
            IsOk = ok;
            Value = value;
            Error = error;
        }

        public static Result<T> Ok(T value)
        {
            return new Result<T>(true, value, null);
        }

        public static Result<T> Fail(string code, string message)
        {
            return new Result<T>(false, default(T), new CoreError(code, message));
        }

        public static Result<T> Fail(CoreError error)
        {
            return new Result<T>(false, default(T), error);
        }

        public override string ToString()
        {
            return IsOk ? "Ok(" + Value + ")" : "Fail(" + Error + ")";
        }
    }
}
