// Controllers/CommentsController.cs
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebApplication2.DTOs;
using WebApplication2.Models;

namespace WebApplication2.Controllers
{
    [ApiController]
    [Authorize]
    public class CommentsController : ControllerBase
    {
        private readonly Exam1Context _context;

        public CommentsController(Exam1Context context)
        {
            _context = context;
        }

        private async Task<User?> GetCurrentUser()
        {
            var email = User.FindFirstValue(ClaimTypes.Name);
            return await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Email == email);
        }

        private object MapComment(TicketsComment c)
        {
            return new
            {
                id = c.Id,
                comment = c.Comment,
                user = c.User != null ? new
                {
                    id = c.User.Id,
                    name = c.User.Name,
                    email = c.User.Email,
                    role = new { id = c.User.Role.Id, name = c.User.Role.Name },
                    created_at = c.User.CreatedAt
                } : null,
                created_at = c.CreatedAt
            };
        }

        [HttpPost("api/tickets/{id}/comments")]
        public async Task<IActionResult> AddComment(int id, [FromBody] CommentDto dto)
        {
            var currentUser = await GetCurrentUser();
            if (currentUser == null) return Unauthorized();

            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();

            var comment = new TicketsComment
            {
                TicketId = id,
                UserId = currentUser.Id,
                Comment = dto.Comment,
                CreatedAt = DateTime.Now
            };

            _context.TicketsComments.Add(comment);
            await _context.SaveChangesAsync();

            var created = await _context.TicketsComments
                .Include(c => c.User).ThenInclude(u => u.Role)
                .FirstOrDefaultAsync(c => c.Id == comment.Id);

            return Ok(MapComment(created));
        }

        [HttpGet("api/tickets/{id}/comments")]
        public async Task<IActionResult> GetComments(int id)
        {
            var currentUser = await GetCurrentUser();
            if (currentUser == null) return Unauthorized();

            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();

            var comments = await _context.TicketsComments
                .Include(c => c.User).ThenInclude(u => u.Role)
                .Where(c => c.TicketId == id)
                .ToListAsync();

            return Ok(comments.Select(MapComment));
        }

        [HttpPatch("api/comments/{id}")]
        public async Task<IActionResult> EditComment(int id, [FromBody] CommentDto dto)
        {
            var currentUser = await GetCurrentUser();
            if (currentUser == null) return Unauthorized();

            var comment = await _context.TicketsComments
                .Include(c => c.User).ThenInclude(u => u.Role)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (comment == null) return NotFound();

            if (currentUser.Role.Name != "MANAGER" && comment.UserId != currentUser.Id)
                return Forbid();

            comment.Comment = dto.Comment;
            await _context.SaveChangesAsync();

            return Ok(MapComment(comment));
        }

        [HttpDelete("api/comments/{id}")]
        public async Task<IActionResult> DeleteComment(int id)
        {
            var currentUser = await GetCurrentUser();
            if (currentUser == null) return Unauthorized();

            var comment = await _context.TicketsComments.FindAsync(id);
            if (comment == null) return NotFound();

            if (currentUser.Role.Name != "MANAGER" && comment.UserId != currentUser.Id)
                return Forbid();

            _context.TicketsComments.Remove(comment);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}