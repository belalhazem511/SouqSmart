namespace SouqSmart.Application.Common.Abstractions;

/// <summary>
/// One-way password hashing. The stored value is self-describing (algorithm, parameters,
/// salt, hash) so the parameters can be raised later without breaking old rows.
/// </summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string passwordHash, string password);
}
