using LeaveManagement.DTO;
using LeaveManagement.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace LeaveManagement.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class EmployeeController : ControllerBase
    {
        private readonly IEmployeeService _employeeService;

        public EmployeeController(IEmployeeService employeeService)
        {
            _employeeService = employeeService;
        }
        [Authorize(Roles = "Manager")]
        [HttpPost("Createemployee")]
        public async Task<IActionResult> CreateEmployee(EmployeeDTO employee) {

                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

            var result =
                await _employeeService.CreateEmployeeAsync(employee);

            return Ok(result);


        }

        // MANAGER ONLY
        [Authorize(Roles = "Manager")]
        [HttpGet]
        public async Task<IActionResult> GetAllEmployees()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(userId, out var managerId))
            {
                return Unauthorized("Invalid manager information.");
            }

            var employees = await _employeeService.GetEmployeesByManagerAsync(managerId);

            return Ok(employees);
        }


        // MANAGER + EMPLOYEE
        [Authorize(Roles = "Manager,Employee")]
        [HttpGet("getbyid/{id}")]
        public async Task<IActionResult> GetEmployeeById(int id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized("You are not authenticated.");
            }

            if (!int.TryParse(userId, out int employeeId))
            {
                return Unauthorized("Invalid employee information.");
            }

            // Employee can only view their own details
            if (User.IsInRole("Employee") && employeeId != id)
            {
                return StatusCode(403, "Employees can view only their own details.");
            }

            var employee = User.IsInRole("Manager")
                ? await _employeeService.GetByIdForManagerAsync(id, employeeId)
                : await _employeeService.GetByIdAsync(id);

            if (employee == null)
            {
                return NotFound("Employee not found.");
            }
            return Ok(employee);
        }


        // EMPLOYEE: their manager and teammates
        [Authorize(Roles = "Employee")]
        [HttpGet("myteam")]
        public async Task<IActionResult> GetMyTeam()
        {
            if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int employeeId))
            {
                return Unauthorized("Invalid employee information.");
            }

            return Ok(await _employeeService.GetMyTeamAsync(employeeId));
        }

        // EMPLOYEE ONLY
        [Authorize(Roles = "Employee,Manager,Admin")]
        [HttpGet("me")]
        public async Task<IActionResult> GetMyDetails()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized("You are not authenticated.");
            }

            if (!int.TryParse(userId, out int employeeId))
            {
                return Unauthorized("Invalid employee information.");
            }

            var employee = await _employeeService.GetByIdAsync(employeeId);

            if (employee == null)
            {
                return NotFound("Employee not found.");
            }

            return Ok(employee);
        }


        // MANAGER + EMPLOYEE
        [Authorize(Roles = "Manager,Employee")]
        [HttpPut("updateemployee/{id}")]
        public async Task<IActionResult> UpdateEmployee(
            int id,
            EmployeewithIDDTO employee)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized("You are not authenticated.");
            }

            if (!int.TryParse(userId, out int employeeId))
            {
                return Unauthorized("Invalid employee information.");
            }

            // Employee can update only their own details
            if (User.IsInRole("Employee") && employeeId != id)
            {
                return StatusCode(403, "Employee Id mismatch and not unauthorized to edit with requested ID.");
            }

            // Manager can update their own details and employees who report to them
            if (User.IsInRole("Manager") && employeeId != id)
            {
                var teamMember =
                    await _employeeService.GetByIdForManagerAsync(id, employeeId);

                if (teamMember == null)
                {
                    return StatusCode(403, "You can edit only your own details and employees in your team.");
                }
            }

            if (id != employee.EmployeeId)
            {
                return BadRequest("Employee Id mismatch.");
            }

            var updatedEmployee =
                await _employeeService.UpdateAsync(employee);

            if (updatedEmployee == null)
            {
                return NotFound("Employee is inactive or not found.");
            }
           
            return Ok(updatedEmployee);
        }


        // MANAGER ONLY
        [Authorize(Roles = "Manager")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteEmployee(int id)
        {
            if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int managerId))
            {
                return Unauthorized("Invalid manager information.");
            }

            // Manager can remove only employees who report to them
            var teamMember =
                await _employeeService.GetByIdForManagerAsync(id, managerId);

            if (teamMember == null)
            {
                return StatusCode(403, "You can remove only employees in your team.");
            }

            var result = await _employeeService.DeleteAsync(id);

            return Ok(result);
        }

        [Authorize(Roles = "Manager")]
        [HttpPut("{id}/status")]
        public async Task<IActionResult> ChangeStatusByManager(
            int id,
            [FromBody] ChangeStatusDTO dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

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
                var result = await _employeeService.ChangeStatusByManagerAsync(
                    managerId,
                    id,
                    dto.IsActive);

                if (!result)
                {
                    return NotFound("Employee not found.");
                }

                return Ok(dto.IsActive
                    ? "Employee activated successfully."
                    : "Employee deactivated successfully.");
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
