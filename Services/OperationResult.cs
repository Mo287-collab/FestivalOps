#nullable enable

namespace FestivalOps.Services
{
   
    /// The outcome of a business operation that returns no data. Using a result
    /// object (instead of parsing "SUCCESS:" strings) lets the controller test
    /// Success directly and show Message to the user.
    
    public class OperationResult
    {
        public bool Success { get; }
        public string Message { get; }

        // Private constructor: instances can only be made with Ok or Fail, so a result can never
        // be built in an inconsistent state.
        private OperationResult(bool success, string message)
        {
            Success = success;
            Message = message;
        }

        public static OperationResult Ok(string message)
        {
            return new OperationResult(true, message);
        }

        public static OperationResult Fail(string message)
        {
            return new OperationResult(false, message);
        }
    }

    
    /// The outcome of a business operation that also returns a value
    /// (for example the new ID, or a list of people).
   
    public class OperationResult<T>
    {
        public bool Success { get; }
        public string Message { get; }

        /// The returned value. Only meaningful when Success is true.
        public T? Value { get; }

        // Same idea for results that carry a value; Fail always carries default (no value).
        private OperationResult(bool success, string message, T? value)
        {
            Success = success;
            Message = message;
            Value = value;
        }

        public static OperationResult<T> Ok(T value, string message = "")
        {
            return new OperationResult<T>(true, message, value);
        }

        public static OperationResult<T> Fail(string message)
        {
            return new OperationResult<T>(false, message, default);
        }
    }
}
