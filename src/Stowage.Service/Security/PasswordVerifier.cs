using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Stowage.Service.Configuration;

namespace Stowage.Service.Security {
    public class PasswordVerifier(IOptions<StowageOptions> options) {
        readonly byte[] expected = Hash(options.Value.AdminPassword);

        public bool Verify(string? password) {
            return CryptographicOperations.FixedTimeEquals(Hash(password ?? ""), expected);
        }

        static byte[] Hash(string value) {
            return SHA256.HashData(Encoding.UTF8.GetBytes(value));
        }
    }
}
