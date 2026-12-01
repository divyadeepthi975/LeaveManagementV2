using LeaveManagement.DTO;
using LeaveManagement.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace LeaveManagement.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PasswordRequestsController : ControllerBase
    {
        private readonly IPasswordRequestService _service;

        public PasswordRequestsController(IPasswordRequestService service)
        {
            _service = service;
        }

        // Employee / Manager on the login screen (not logged in)
        [AllowAnonymous]
        [EnableRateLimiting("forgot-password")]
        [HttpPost("forgot")]
        public async Task<IActionResult> Forgot([FromBody] ForgotPasswordRequestDTO dto)
        {
            await _service.CreateForgotRequestAsync(dto.Username);

            // Same message whether or not the account exists
            return Ok(new
            {
                message = "Your request has been sent to the administrator. " +
                          "You will receive a new password from them."
            });
        }

        // Admin: list requests. Default is Pending; ?status=All returns the full history.
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? status = "Pending")
        {
            var filter = string.Equals(status, "All", StringComparison.OrdinalIgnoreCase)
                ? null
                : status;

            return Ok(await _service.GetRequestsAsync(filter));
        }

        // Admin: set a new password for the user and close the request
        [Authorize(Roles = "Admin")]
        [HttpPut("{id:int}/approve")]
        public async Task<IActionResult> Approve(
            int id,
            [FromBody] ApprovePasswordRequestDTO dto)
        {
            if (!TryGetUserId(out var adminId))
            {
                return Unauthorized("Invalid admin information.");
            }

            try
            {
                await _service.ApproveAsync(id, adminId, dto);
                return Ok(new { message = "Password updated successfully." });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // Admin: reject the request without changing the password
        [Authorize(Roles = "Admin")]
        [HttpPut("{id:int}/reject")]
        public async Task<IActionResult> Reject(
            int id,
            [FromBody] RejectPasswordRequestDTO dto)
        {
            if (!TryGetUserId(out var adminId))
            {
                return Unauthorized("Invalid admin information.");
            }

            try
            {
                await _service.RejectAsync(id, adminId, dto);
                return Ok(new { message = "Request rejected." });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        private bool TryGetUserId(out int id) =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out id);
    }
}
