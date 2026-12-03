using Microsoft.Extensions.Options;
using Stowage.Service.Configuration;
using Stowage.Service.Security;

namespace Stowage.Service.Tests.Security {
    [TestFixture]
    public class PasswordVerifierTests {
        readonly PasswordVerifier verifier = new(Options.Create(new StowageOptions { AdminPassword = "correct horse" }));

        [TestCase("correct horse", true)]
        [TestCase("Correct horse", false)]
        [TestCase("correct horse ", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void Verify_Password_AcceptsOnlyExactMatch_Test(string? password, bool expected) {
            Assert.That(verifier.Verify(password), Is.EqualTo(expected));
        }
    }
}
