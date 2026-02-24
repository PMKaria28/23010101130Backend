// Controllers/TicketsController.cs
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebApplication2.DTOs;
using WebApplication2.Models;

namespace WebApplication2.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class TicketsController : ControllerBase
    {
        private readonly Exam1Context _context;

        public TicketsController(Exam1Context context)
        {
            _context = context;
        }

        private async Task<User?> GetCurrentUser()
        {
            var email = User.FindFirstValue(ClaimTypes.Name);
            return await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Email == email);
        }

        private object MapUser(User? u)
        {
            if (u == null) return null;
            return new
            {
                id = u.Id,
                name = u.Name,
                email = u.Email,
                role = new { id = u.Role.Id, name = u.Role.Name },
                created_at = u.CreatedAt
            };
        }

        private object MapTicket(Ticket t)
        {
            return new
            {
                id = t.Id,
                title = t.Title,
                description = t.Description,
                status = t.Status,
                priority = t.Priority,
                created_by = MapUser(t.CreatedByNavigation),
                assigned_to = t.AssignedToNavigation != null ? MapUser(t.AssignedToNavigation) : null,
                created_at = t.CreatedAt
            };
        }

        private async Task<Ticket?> GetTicketWithIncludes(int id)
        {
            return await _context.Tickets
                .Include(t => t.CreatedByNavigation).ThenInclude(u => u.Role)
                .Include(t => t.AssignedToNavigation).ThenInclude(u => u.Role)
                .FirstOrDefaultAsync(t => t.Id == id);
        }

        [HttpPost]
        public async Task<IActionResult> CreateTicket([FromBody] CreateTicketDto dto)
        {
            var currentUser = await GetCurrentUser();
            if (currentUser == null) return Unauthorized();

            var validPriorities = new[] { "LOW", "MEDIUM", "HIGH" };
            if (!validPriorities.Contains(dto.Priority))
                return BadRequest(new { message = "Invalid priority" });

            var ticket = new Ticket
            {
                Title = dto.Title,
                Description = dto.Description,
                Priority = dto.Priority,
                Status = "OPEN",
                CreatedBy = currentUser.Id,
                CreatedAt = DateTime.Now
            };

            _context.Tickets.Add(ticket);
            await _context.SaveChangesAsync();

            var created = await GetTicketWithIncludes(ticket.Id);
            return Ok(MapTicket(created));
        }

        [HttpGet]
        public async Task<IActionResult> GetTickets()
        {
            var currentUser = await GetCurrentUser();
            if (currentUser == null) return Unauthorized();

            IQueryable<Ticket> query = _context.Tickets
                .Include(t => t.CreatedByNavigation).ThenInclude(u => u.Role)
                .Include(t => t.AssignedToNavigation).ThenInclude(u => u.Role);

            if (currentUser.Role.Name == "MANAGER")
            {
                // all tickets
            }
            else if (currentUser.Role.Name == "SUPPORT")
            {
                query = query.Where(t => t.AssignedTo == currentUser.Id);
            }
            else
            {
                query = query.Where(t => t.CreatedBy == currentUser.Id);
            }

            var tickets = await query.ToListAsync();
            return Ok(tickets.Select(MapTicket));
        }

        [HttpPatch("{id}/assign")]
        public async Task<IActionResult> AssignTicket(int id, [FromBody] AssignDto dto)
        {
            var currentUser = await GetCurrentUser();
            if (currentUser == null) return Unauthorized();

            if (currentUser.Role.Name != "MANAGER" && currentUser.Role.Name != "SUPPORT")
                return Forbid();

            var ticket = await GetTicketWithIncludes(id);
            if (ticket == null) return NotFound();

            var userToAssign = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == dto.UserId);
            if (userToAssign == null) return BadRequest(new { message = "User not found" });

            ticket.AssignedTo = dto.UserId;
            ticket.AssignedToNavigation = userToAssign;
            await _context.SaveChangesAsync();

            var updated = await GetTicketWithIncludes(id);
            return Ok(MapTicket(updated));
        }

        [HttpPatch("{id}/status")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateStatusDto dto)
        {
            var currentUser = await GetCurrentUser();
            if (currentUser == null) return Unauthorized();

            if (currentUser.Role.Name != "MANAGER" && currentUser.Role.Name != "SUPPORT")
                return Forbid();

            var validStatuses = new[] { "OPEN", "IN_PROGRESS", "RESOLVED", "CLOSED" };
            if (!validStatuses.Contains(dto.Status))
                return BadRequest(new { message = "Invalid status" });

            var ticket = await GetTicketWithIncludes(id);
            if (ticket == null) return NotFound();

            var log = new TicketStatusLog
            {
                TicketId = ticket.Id,
                OldStatus = ticket.Status,
                NewStatus = dto.Status,
                ChangedBy = currentUser.Id,
                ChangedAt = DateTime.Now
            };
            _context.TicketStatusLogs.Add(log);

            ticket.Status = dto.Status;
            await _context.SaveChangesAsync();

            var updated = await GetTicketWithIncludes(id);
            return Ok(MapTicket(updated));
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteTicket(int id)
        {
            var currentUser = await GetCurrentUser();
            if (currentUser == null) return Unauthorized();

            if (currentUser.Role.Name != "MANAGER")
                return Forbid();

            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();

            _context.Tickets.Remove(ticket);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}