using BUSSINES.DTOs;
using BUSSINES.Services;
using Microsoft.AspNetCore.Mvc;

namespace PRACTICA.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    public class UserController : ControllerBase
    {
        private readonly IUserService _userService;

        public UserController(IUserService userService)
        {
            _userService = userService;
        }

        [HttpGet]
        public async Task<ActionResult<List<UserDTO>>> GetAll(CancellationToken cancellation)
        {
            return Ok(await _userService.GetAll(cancellation));
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<UserDTO>> GetById(int id, CancellationToken cancellation)
        {
            return Ok(await _userService.GetById(id, cancellation));
        }

        [HttpGet]
        [Route("/search({name})")]
        public async Task<ActionResult<List<UserDTO>>> GetByName(string name, CancellationToken cancellation)
        {
            return Ok(await _userService.GetByName(name, cancellation));
        }

        [HttpPost]
        public async Task<ActionResult<UserDTO>> Create(UserDTO user, CancellationToken cancellation)
        {
            UserDTO created = await _userService.Create(user, cancellation);

            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }

        [HttpPut]
        public async Task<ActionResult> Update(UserDTO user, CancellationToken cancellation)
        {
            await _userService.Update(user, cancellation);

            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id, CancellationToken cancellation)
        {
            await _userService.Delete(id, cancellation);

            return NoContent();
        }

    }
}
