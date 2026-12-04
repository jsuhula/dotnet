using BUSSINES.Data;
using BUSSINES.DTOs;
using BUSSINES.Exceptions;
using BUSSINES.Models;
using Microsoft.EntityFrameworkCore;

namespace BUSSINES.Services
{
    public class UserService : IUserService
    {

        private readonly AppDbContext _context;

        public UserService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<UserDTO>> GetAll(CancellationToken cancellation)
        {
            return await _context.Users.AsNoTracking()
                                        .Select(u => new UserDTO { 
                                                Id = u.Id ,
                                                Email = u.Email,
                                                FullName = u.FullName,
                                                IsActive = u.IsActive
                                        })
                                        .ToListAsync(cancellation);
        }

        public async Task<UserDTO> GetById(int id, CancellationToken cancellation)
        {
            if (id <= 0) throw new BadRequestException("El ID proporcionado no es válido");

            User? userDb = await _context.Users.FirstOrDefaultAsync(u => u.Id == id, cancellation);

            if (userDb == null) throw new NotFoundException($"El usuario con ID: {id} no fué encontrado");

            return new UserDTO
            {
                Id = userDb.Id,
                Email = userDb.Email,
                FullName = userDb.FullName,
                IsActive = userDb.IsActive
            };
        }

        public async Task<List<UserDTO>> GetByName(string name, CancellationToken cancellation)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new BadRequestException("El nombre de usuario ingresado no es válido para la búsqueda");

            string search = name.Trim().ToLower();

            return await _context.Users.AsNoTracking()
                                        .Where(u => u.FullName != null && u.FullName.ToLower().Contains(search))
                                        .Select(u => new UserDTO {
                                            Id = u.Id,
                                            Email = u.Email,
                                            FullName = u.FullName,
                                            IsActive = u.IsActive

                                        }).ToListAsync(cancellation);
        }

        public async Task<UserDTO> Create(UserDTO user, CancellationToken cancellation)
        {
            if (!IsValidUser(user)) throw new BadRequestException("Asegurece de llenar todos los campos");

            string normalizedEmail = user.Email.Trim();
            string normalizedFullName = user.FullName.Trim();

            User? userDb = await _context.Users.FirstOrDefaultAsync(u => u.Email != null && u.Email == normalizedEmail, cancellation);

            if (userDb != null) throw new ConflictException($"El email: {normalizedEmail} no está disponible para usarse");

            User newCreated = new User
            {
                Id = 0,
                Email = normalizedEmail,
                FullName = normalizedFullName,
                IsActive = user.IsActive,
                CreatedAtUtc = DateTime.UtcNow
            };

            _context.Users.Add(newCreated);

            await _context.SaveChangesAsync(cancellation);

            return new UserDTO
            {
                Id = newCreated.Id,
                Email = newCreated.Email,
                FullName = newCreated.FullName,
                IsActive = newCreated.IsActive
            };
        }

        public async Task Update(UserDTO user, CancellationToken cancellation)
        {
            if (user.Id <= 0) throw new BadRequestException("El ID del usuario no es válido");
            if (!IsValidUser(user)) throw new BadRequestException("Asegurece de llenar todos los campos");

            User? userdb = await _context.Users.FirstOrDefaultAsync(u => u.Id == user.Id, cancellation);

            string normalizedEmail = user.Email.Trim();
            string normalizedFullName = user.FullName.Trim();

            if (userdb == null) throw new NotFoundException("El usuario no existe en la base de datos");

            if (!normalizedEmail.Equals(userdb.Email))
            {
                bool isEmailOcuped = await _context.Users.AsNoTracking().AnyAsync(u => u.Email != null && u.Email.Equals(normalizedEmail), cancellation);
                if (isEmailOcuped) throw new ConflictException("El email para actualizar el registro ya se encuentra ocupado");
            }

            userdb.Email = normalizedEmail;
            userdb.FullName = normalizedFullName;
            userdb.IsActive = user.IsActive;

            await _context.SaveChangesAsync(cancellation);
        }

        public async Task Delete(int id, CancellationToken cancellation)
        {
            if (id <= 0) throw new BadRequestException("El ID proporcionado no es válido");

            User? userDb = await _context.Users.FirstOrDefaultAsync(u => u.Id == id, cancellation);

            if (userDb == null) throw new NotFoundException("El usuario no existe en la base de datos");

            bool hasWalletActive = await _context.Wallets.AsNoTracking().AnyAsync(w => w.UserId == userDb.Id);

            if (hasWalletActive) throw new ConflictException("El usuario no puede eliminarse porque tiene una billetera activa");

            _context.Users.Remove(userDb);
            await _context.SaveChangesAsync(cancellation);

        }

        private bool IsValidUser(UserDTO user)
        {
            return !(string.IsNullOrWhiteSpace(user.Email)
                    || string.IsNullOrWhiteSpace(user.FullName));
        }


    }
}
