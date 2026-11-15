namespace SV22T1080045.Shop.Common.Result
{
    public class LoginResult<T>
    {
        public bool IsSuccessed { get; set; }
        public bool IsLockout { get; set; }
        public string Message { get; set; } = string.Empty;
        public T ResultObj { get; set; } = default!;
    }
    public class ApiLoginResult<T> : LoginResult<T>
    {
        public ApiLoginResult(T result, string message = "", bool isSuccessed = true, bool isLockout = false)
        {
            IsSuccessed = isSuccessed;
            Message = message;
            IsLockout = isLockout;
            ResultObj = result;
        }
    }
}