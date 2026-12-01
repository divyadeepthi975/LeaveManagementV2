using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LeaveManagement.Mobile.Helpers;
using LeaveManagement.Mobile.Models;

namespace LeaveManagement.Mobile.Services;

public class AuthService
{
    private readonly HttpClient _http;
    private readonly SessionService _session;

    public AuthService(HttpClient http, SessionService session)
    {
        _http = http;
        _session = session;
    }

    public async Task<LoginResult> LoginAsync(string username, string password)
    {
        try
        {
            var response = await _http.PostAsJsonAsync(
                Constants.LoginPath,
                new LoginRequest { Username = username, Password = password });

            if (response.IsSuccessStatusCode)
            {
                var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
                if (login is null || string.IsNullOrWhiteSpace(login.Token))
                    return new LoginResult(false, "The server returned an unexpected response.");

                await _session.SaveAsync(login);
                return new LoginResult(true);
            }

            return response.StatusCode switch
            {
                HttpStatusCode.BadRequest => new LoginResult(false, "Enter a valid username and password."),
                HttpStatusCode.Unauthorized => new LoginResult(false, "Username or password is incorrect."),
                HttpStatusCode.Forbidden => new LoginResult(false, "This account is not allowed to sign in. Contact your administrator."),
                _ => new LoginResult(false, $"Sign-in failed (error {(int)response.StatusCode}). Try again.")
            };
        }
        catch (HttpRequestException)
        {
            return new LoginResult(false, "Can't reach the server. Check that the API is running and the URL is correct.");
        }
        catch (TaskCanceledException)
        {
            return new LoginResult(false, "The server took too long to respond. Try again.");
        }
    }

    /// <summary>Sends a forgot-password request to the admin. No sign-in needed.</summary>
    public async Task<LoginResult> RequestPasswordResetAsync(string username)
    {
        try
        {
            var response = await _http.PostAsJsonAsync(
                Constants.ForgotPasswordPath,
                new ForgotPasswordRequest { Username = username });

            if (response.IsSuccessStatusCode)
                return new LoginResult(true);

            return (int)response.StatusCode switch
            {
                400 => new LoginResult(false, "Enter a valid email address."),
                429 => new LoginResult(false, "Too many requests from this device. Please wait a few minutes and try again."),
                _ => new LoginResult(false, $"The request could not be sent (error {(int)response.StatusCode}). Try again.")
            };
        }
        catch (HttpRequestException)
        {
            return new LoginResult(false, "Can't reach the server. Check that the API is running and the URL is correct.");
        }
        catch (TaskCanceledException)
        {
            return new LoginResult(false, "The server took too long to respond. Try again.");
        }
    }

    public void Logout() => _session.Clear();
}

public class ApiService
{
    private readonly HttpClient _http;
    private readonly SessionService _session;

    public ApiService(HttpClient http, SessionService session)
    {
        _http = http;
        _session = session;
    }

    public Task<ApiResult<DashboardSummaryDto>> GetDashboardSummaryAsync() =>
        SendAsync<DashboardSummaryDto>(HttpMethod.Get, "api/dashboard/leave-summary");

    /// <summary>Rows behind a dashboard card, e.g. "managers", "pending", "on-leave-today".</summary>
    public Task<ApiResult<List<DashboardDetailDto>>> GetDashboardDetailsAsync(string card) =>
        SendAsync<List<DashboardDetailDto>>(HttpMethod.Get, $"api/dashboard/details/{Uri.EscapeDataString(card)}");

    public Task<ApiResult<List<EmployeeDto>>> GetEmployeesAsync() =>
        SendAsync<List<EmployeeDto>>(HttpMethod.Get, "api/employee");

    public Task<ApiResult<EmployeeDto>> GetMyDetailsAsync() =>
        SendAsync<EmployeeDto>(HttpMethod.Get, "api/employee/me");

    public Task<ApiResult<MyTeamDto>> GetMyTeamAsync() =>
        SendAsync<MyTeamDto>(HttpMethod.Get, "api/employee/myteam");

    public Task<ApiResult<List<LeaveTypeDto>>> GetLeaveTypesAsync() =>
        SendAsync<List<LeaveTypeDto>>(HttpMethod.Get, "api/leavetypes/getall");

    public Task<ApiResult<List<LeaveBalanceDto>>> GetLeaveBalanceAsync(int employeeId) =>
        SendAsync<List<LeaveBalanceDto>>(HttpMethod.Get, $"api/employees/{employeeId}/leave-balance");

    public Task<ApiResult<List<LeaveRequestDto>>> GetLeavesAsync(int? employeeId = null) =>
        SendAsync<List<LeaveRequestDto>>(HttpMethod.Get, employeeId is null ? "api/leaves" : $"api/leaves?employeeid={employeeId}");

    public Task<ApiResult<LeaveRequestDto>> ApplyLeaveAsync(ApplyLeaveRequest request) =>
        SendAsync<LeaveRequestDto>(HttpMethod.Post, "api/leaves", request);

    // The API answers approve/reject with a plain sentence ("Your Leave is approved"), not JSON,
    // so only the success status is used.
    public Task<ApiResult> ApproveLeaveAsync(LeaveActionRequest request) =>
        SendNoContentAsync(HttpMethod.Put, $"api/leaves/{request.Id}/approve", request);

    public Task<ApiResult> RejectLeaveAsync(LeaveActionRequest request) =>
        SendNoContentAsync(HttpMethod.Put, $"api/leaves/{request.Id}/reject", request);

    /// <summary>Employee withdraws their own pending (or approved, not yet started) request.</summary>
    public Task<ApiResult> WithdrawLeaveAsync(int leaveRequestId) =>
        SendNoContentAsync(HttpMethod.Put, $"api/leaves/{leaveRequestId}/withdraw");

    public Task<ApiResult<List<EmployeeDto>>> GetAllUsersAsync() =>
        SendAsync<List<EmployeeDto>>(HttpMethod.Get, "api/admin/users");

    public Task<ApiResult> CreateAdminEmployeeAsync(CreateUserRequest request) =>
        SendNoContentAsync(HttpMethod.Post, "api/admin/employees", request);

    public Task<ApiResult> CreateManagerAsync(CreateUserRequest request) =>
        SendNoContentAsync(HttpMethod.Post, "api/admin/managers", request);

    public Task<ApiResult> ChangeUserStatusAsync(int employeeId, bool isActive) =>
        SendNoContentAsync(HttpMethod.Put, $"api/admin/users/{employeeId}/status?employeeId={employeeId}", new ChangeStatusRequest { IsActive = isActive });

    public Task<ApiResult> ChangeEmployeeStatusByManagerAsync(int employeeId, bool isActive) =>
        SendNoContentAsync(HttpMethod.Put, $"api/employee/{employeeId}/status", new ChangeStatusRequest { IsActive = isActive });

    public Task<ApiResult<EmployeeDto>> GetEmployeeByIdAsync(int employeeId) =>
        SendAsync<EmployeeDto>(HttpMethod.Get, $"api/employee/getbyid/{employeeId}");

    public Task<ApiResult> CreateEmployeeByManagerAsync(CreateUserRequest request) =>
        SendNoContentAsync(HttpMethod.Post, "api/employee/createemployee", request);

    public Task<ApiResult<EmployeeDto>> UpdateEmployeeAsync(int employeeId, EmployeeDto employee) =>
        SendAsync<EmployeeDto>(HttpMethod.Put, $"api/employee/updateemployee/{employeeId}", employee);

    public Task<ApiResult> DeleteEmployeeAsync(int employeeId) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/employee/{employeeId}");

    public Task<ApiResult<LeaveTypeDto>> CreateLeaveTypeAsync(CreateLeaveTypeRequest request) =>
        SendAsync<LeaveTypeDto>(HttpMethod.Post, "api/leavetypes/create-leavetype", request);

    public Task<ApiResult<LeaveTypeDto>> UpdateLeaveTypeAsync(UpdateLeaveTypeRequest request) =>
        SendAsync<LeaveTypeDto>(HttpMethod.Put, $"api/leavetypes/update-leavetype/{request.Leavetypeid}", request);

    public Task<ApiResult> ActivateLeaveTypeAsync(int id) =>
        SendNoContentAsync(HttpMethod.Put, $"api/admin/leave-types/{id}/activate", new { });

    public Task<ApiResult> DeactivateLeaveTypeAsync(int id) =>
        SendNoContentAsync(HttpMethod.Put, $"api/admin/leave-types/{id}/deactivate", new { });

    public Task<ApiResult> DeleteLeaveTypeAsync(int id) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/leavetypes/delete-leavetype/{id}");

    public Task<ApiResult<List<LeaveRequestDto>>> GetEmployeeLeavesAsync(int employeeId) =>
        SendAsync<List<LeaveRequestDto>>(HttpMethod.Get, $"api/employees/{employeeId}/leaves");

    public Task<ApiResult<LeaveRequestDto>> GetLeaveByIdAsync(int id) =>
        SendAsync<LeaveRequestDto>(HttpMethod.Get, $"api/leaves/{id}");

    public Task<ApiResult> ChangeUserToManagerAsync(int employeeId) =>
        SendNoContentAsync(HttpMethod.Put, $"api/admin/users/{employeeId}/change-to-manager?employeeId={employeeId}", new { });

    public Task<ApiResult> ChangeUserToEmployeeAsync(int employeeId, int managerId) =>
        SendNoContentAsync(
            HttpMethod.Put,
            $"api/admin/users/{employeeId}/change-to-employee?employeeId={employeeId}",
            new ChangeToEmployeeRequest { ManagerId = managerId });

    public Task<ApiResult<EmployeeDto>> GetAdminEmployeeByIdAsync(int employeeId) =>
        SendAsync<EmployeeDto>(HttpMethod.Get, $"api/admin/employees/{employeeId}?employeeId={employeeId}");
    public Task<ApiResult<EmployeeDto>> UpdateAdminEmployeeAsync(int employeeId, EmployeeDto employee) =>
        SendAsync<EmployeeDto>(HttpMethod.Put, $"api/admin/employees/{employeeId}?employeeId={employeeId}", employee);

    // ---------------- Passwords ----------------

    /// <summary>Signed-in user changes their own password. Takes effect immediately.</summary>
    public Task<ApiResult> ChangePasswordAsync(ChangePasswordRequest request) =>
        SendNoContentAsync(HttpMethod.Post, "api/login/change-password", request);

    /// <summary>Admin: forgot-password requests still waiting (used for the Home count).</summary>
    public Task<ApiResult<List<PasswordRequestDto>>> GetPendingPasswordRequestsAsync() =>
        SendAsync<List<PasswordRequestDto>>(HttpMethod.Get, "api/passwordrequests?status=Pending");

    /// <summary>Admin: every forgot-password request, pending and handled.</summary>
    public Task<ApiResult<List<PasswordRequestDto>>> GetAllPasswordRequestsAsync() =>
        SendAsync<List<PasswordRequestDto>>(HttpMethod.Get, "api/passwordrequests?status=All");

    /// <summary>Admin: sets the new password for the user and closes the request.</summary>
    public Task<ApiResult> SetPasswordForRequestAsync(int requestId, string newPassword) =>
        SendNoContentAsync(HttpMethod.Put, $"api/passwordrequests/{requestId}/approve",
            new SetPasswordRequest { NewPassword = newPassword });

    /// <summary>Admin: closes the request without changing the password.</summary>
    public Task<ApiResult> RejectPasswordRequestAsync(int requestId, string? remarks) =>
        SendNoContentAsync(HttpMethod.Put, $"api/passwordrequests/{requestId}/reject",
            new RejectPasswordRequest { Remarks = remarks });

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body = null)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (_session is not null && !string.IsNullOrWhiteSpace(_session.Token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _session.Token);
            }

            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            using var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                return ApiResult<T>.Fail(await ReadErrorAsync(response));
            }

            if (typeof(T) == typeof(object) || response.Content.Headers.ContentLength == 0)
            {
                return ApiResult<T>.Ok(default);
            }

            var value = await response.Content.ReadFromJsonAsync<T>();
            return ApiResult<T>.Ok(value);
        }
        catch (Exception ex)
        {
            return ApiResult<T>.Fail(ex.Message);
        }
    }

    private async Task<ApiResult> SendNoContentAsync(HttpMethod method, string path, object? body = null)
    {
        var result = await SendAsync<object>(method, path, body);
        return result.Success ? ApiResult.Ok() : ApiResult.Fail(result.Message);
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        if (!string.IsNullOrWhiteSpace(body))
        {
            return body;
        }

        // No message from the server: explain the common cases in plain words.
        return (int)response.StatusCode switch
        {
            401 => "Your session has expired. Please sign out and sign in again.",
            403 => "You don't have permission to do this.",
            404 => "The server doesn't support this action yet. Please make sure the API is restarted with the latest version.",
            429 => "Too many requests. Please wait a few minutes and try again.",
            >= 500 => "The server ran into a problem. Please try again in a moment.",
            _ => $"Request failed: {(int)response.StatusCode} {response.ReasonPhrase}"
        };
    }
}
