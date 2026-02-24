// Controllers/UsersController.cs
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
    [Authorize(Roles = "MANAGER")]
    public class UsersController : ControllerBase
    {
        private readonly Exam1Context _context;

        public UsersController(Exam1Context context)
        {
            _context = context;
        }

        private object MapUser(User u)
        {
            return new
            {
                id = u.Id,
                name = u.Name,
                email = u.Email,
                role = new { id = u.Role.Id, name = u.Role.Name },
                created_at = u.CreatedAt
            };
        }

        [HttpPost]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserDto dto)
        {
            var validRoles = new[] { "MANAGER", "SUPPORT", "USER" };
            if (!validRoles.Contains(dto.Role))
                return BadRequest(new { message = "Invalid role" });

            var role = await _context.Roles.FirstOrDefaultAsync(r => r.Name == dto.Role);
            if (role == null) return BadRequest(new { message = "Role not found" });

            var exists = await _context.Users.AnyAsync(u => u.Email == dto.Email);
            if (exists) return BadRequest(new { message = "Email already exists" });

            var user = new User
            {
                Name = dto.Name,
                Email = dto.Email,
                Password = dto.Password,
                RoleId = role.Id,
                CreatedAt = DateTime.Now
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            user.Role = role;
            return Ok(MapUser(user));
        }

        [HttpGet]
        public async Task<IActionResult> GetUsers()
        {
            var users = await _context.Users.Include(u => u.Role).ToListAsync();
            return Ok(users.Select(MapUser));
        }
    }
}