using BUSSINES.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BUSSINES.Services
{
    public interface IUserService
    {
        Task<List<UserDTO>> GetAll(CancellationToken cancellation);
        Task<UserDTO> GetById(int id, CancellationToken cancellation);
        Task<List<UserDTO>> GetByName(string name, CancellationToken cancellation);
        Task<UserDTO> Create(UserDTO user, CancellationToken cancellation);
        Task Update(UserDTO user, CancellationToken cancellation);
        Task Delete(int id, CancellationToken cancellation);
    }
}
