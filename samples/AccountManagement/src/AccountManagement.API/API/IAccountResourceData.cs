using AccountManagement.Domain;
using Compze.Abstractions;
using AccountManagement.Domain.Passwords;

namespace AccountManagement.API;

public interface IAccountResourceData
{
   EntityId Id { get; }
   Email Email { get; }
   Password Password { get; }
}