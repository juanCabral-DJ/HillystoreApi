namespace HillyStore.Application.Common.Models;

public class ApiError
{
    public int Status { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public IDictionary<string, string[]>? Errors { get; set; }

    public ApiError() { }

    public ApiError(int status, string code, string message, IDictionary<string, string[]>? errors = null)
    {
        Status = status;
        Code = code;
        Message = message;
        Errors = errors;
    }
}
