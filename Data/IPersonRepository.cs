#nullable enable
using System.Collections.Generic;
using FestivalOps.Models;

namespace FestivalOps.Data
{
    /// 
    /// The contract of the Data Access layer. The business layer depends on this
    /// interface, not on MySQL, so the storage could be swapped (for example for a
    /// test double) without touching any business code (Dependency Inversion).
    /// Every method may throw DataAccessException if the database fails.
    
    public interface IPersonRepository
    {
        /// Opens a connection to prove the database is reachable.</summary>
        /// <exception cref="DataAccessException">Thrown with a helpful message when it is not.</exception>
        void VerifyConnection();
        int Add(Person person);
        Person? GetById(int personId);
        IReadOnlyList<Person> GetAll();
        IReadOnlyList<Person> GetByRole(PersonRole role);
        IReadOnlyList<Person> Search(string term);
        bool Update(Person person);
        bool Delete(int personId);
        bool EmailExists(string email, int? excludePersonId = null);
    }
}
