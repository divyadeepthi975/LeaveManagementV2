using LeaveManagement.DTO;
using LeaveManagement.Models.Entities;
using LeaveManagement.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;

namespace LeaveManagement.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class LeavesController : ControllerBase
    {
        private readonly ILeaveService _leaveService;

        public LeavesController(ILeaveService leaveService)
        {
            _leaveService = leaveService;
        }


        // POST: api/Leaves
        // Employee can apply for leave
        [Authorize(Roles = "Employee")]
        [HttpPost]
        public async Task<IActionResult> ApplyLeave(
            [FromBody] LeaverequestDTO leaverequest)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            // Get logged-in employee ID from JWT
            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized("You are not authenticated.");
            }

            if (!int.TryParse(userId, out int employeeId))
            {
                return Unauthorized("Invalid employee information.");
            }

            // Employee can apply leave only for themselves
            if (employeeId != leaverequest.employeeid)
            {
                return StatusCode(
                    403,
                    "Employees can apply for leave only for themselves.");
            }

            try
            {
                var result =
                    await _leaveService.ApplyLeaveAsync(leaverequest);

                return CreatedAtAction(
                    nameof(GetById),
                    new { id = result!.leaverequestid },
                    result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }


        // GET: api/Leaves
        // Manager can view all leaves
        [Authorize(Roles = "Manager,Employee")]
        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] int? employeeid,
            [FromQuery] int? leaveTypeId,
            [FromQuery] string? status,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            // Get logged-in employee ID from JWT
            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized("You are not authenticated.");
            }

            if (!int.TryParse(userId, out int employeeId))
            {
                return Unauthorized("Invalid employee information.");
            }

           
            if (User.IsInRole("Employee") && employeeId != employeeid)
            {
                return StatusCode(
                    403,
                    "Employees can get leave information about which they are applied.");
            }

            var managerScopeId =
                User.IsInRole("Manager")
                    ? employeeId
                    : null as int?;

            var result =
                await _leaveService.GetAllLeavesAsync(
                    employeeid,
                    leaveTypeId,
                    status,
                    fromDate,
                    toDate,
                    managerScopeId);
            if (result.IsNullOrEmpty())
            {
                return StatusCode(
                    404,
                    "No Leave Requests Found");
            }

            return Ok(result);
        }

        [Authorize(Roles = "Manager,Employee")]
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized("You are not authenticated.");
            }

            if (!int.TryParse(userId, out int employeeId))
            {
                return Unauthorized("Invalid employee information.");
            }

            var managerScopeId =
                User.IsInRole("Manager")
                    ? employeeId
                    : null as int?;

            var result =
                await _leaveService.GetLeaveByIdAsync(id, managerScopeId);

            if (result==null)
            {
                return StatusCode(
                    404,
                    $"Employees with this LeaveRequest ID-{id} not found");
            }

            // Employee can only view their own leave
            if (User.IsInRole("Employee") &&
                result.employeeid != employeeId)
            {
                return StatusCode(
                    403,
                    "Employees can view only their own leave requests.");
            }

            LeaveRequestGetDTO leaverequest =
                new LeaveRequestGetDTO();

            leaverequest.leaverequestid =
                result.leaverequestid;

            leaverequest.employeeid =
                result.employeeid;

            leaverequest.leavetypeid =
                result.leavetypeid;

            leaverequest.fromdate =
                result.fromdate;

            leaverequest.todate =
                result.todate;

            leaverequest.reason =
                result.reason;

            leaverequest.status =
                result.status;

            leaverequest.applieddate =
                result.applieddate;

            leaverequest.approvedby =
                result.approvedby;

            leaverequest.comments =
                result.comments;

            return Ok(leaverequest);
        }


        // GET: /api/employees/{employeeId}/leaves
        // Manager can view any employee's leaves
        // Employee can view only their own leaves
        [Authorize(Roles = "Manager,Employee")]
        [HttpGet("/api/employees/{employeeId}/leaves")]
        public async Task<IActionResult> GetEmployeeLeaves(
            int employeeId)
        {
            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized("You are not authenticated.");
            }

            if (!int.TryParse(userId, out int loggedInEmployeeId))
            {
                return Unauthorized("Invalid employee information.");
            }

            // Employee can only view their own leaves
            if (User.IsInRole("Employee") &&
                loggedInEmployeeId != employeeId)
            {
                return StatusCode(
                    403,
                    "Employees can view only their own leave requests.");
            }

            var managerScopeId =
                User.IsInRole("Manager")
                    ? loggedInEmployeeId
                    : null as int?;

            var result =
                await _leaveService.GetEmployeeLeavesAsync(
                    employeeId,
                    managerScopeId);
            if (result.IsNullOrEmpty())
            {
                return StatusCode(
                    404,
                    $"Employees with this ID-{employeeId} not found");
            }

            return Ok(result);
        }


        // PUT: api/Leaves/{id}/approve
        // Only Manager can approve leave
        [Authorize(Roles = "Manager")]
        [HttpPut("{id}/approve")]
        public async Task<IActionResult> Approve(
            int id,
            [FromBody] LeaveActionDTO leave)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            // Make sure URL ID and body ID match
            if (id != leave.id)
            {
                return BadRequest(
                    "Leave request ID in URL and request body do not match.");
            }

            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized("You are not authenticated.");
            }

            if (!int.TryParse(userId, out int managerId))
            {
                return Unauthorized("Invalid manager information.");
            }

            try
            {
                leave.approvedby = User.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty;
                var result =
                    await _leaveService.ApproveLeaveAsync(leave, managerId);

                if (result == null)
                {
                    return NotFound(
                        $"Leave request with ID {id} not found.");
                }

                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }


        // PUT: api/Leaves/{id}/reject
        // Only Manager can reject leave
        [Authorize(Roles = "Manager")]
        [HttpPut("{id}/reject")]
        public async Task<IActionResult> Reject(
            int id,
            [FromBody] LeaveActionDTO leave)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            // Make sure URL ID and body ID match
            if (id != leave.id)
            {
                return BadRequest(
                    "Leave request ID in URL and request body do not match.");
            }

            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized("You are not authenticated.");
            }

            if (!int.TryParse(userId, out int managerId))
            {
                return Unauthorized("Invalid manager information.");
            }

            try
            {
                leave.approvedby = User.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty;
                var result =
                    await _leaveService.RejectLeaveAsync(leave, managerId);

                if (result == null)
                {
                    return NotFound(
                        $"Leave request with ID {id} not found.");
                }

                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }


        // PUT: api/Leaves/{id}/withdraw
        // Employee withdraws their own pending request, or approved leave that hasn't started yet
        [Authorize(Roles = "Employee")]
        [HttpPut("{id}/withdraw")]
        public async Task<IActionResult> Withdraw(int id)
        {
            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized("You are not authenticated.");
            }

            if (!int.TryParse(userId, out int employeeId))
            {
                return Unauthorized("Invalid employee information.");
            }

            try
            {
                var result = await _leaveService.WithdrawLeaveAsync(id, employeeId);

                if (result == null)
                {
                    return NotFound($"Leave request with ID {id} not found.");
                }

                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}