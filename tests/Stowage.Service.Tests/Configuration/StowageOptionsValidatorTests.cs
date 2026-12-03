using Stowage.Service.Configuration;

namespace Stowage.Service.Tests.Configuration {
    [TestFixture]
    public class StowageOptionsValidatorTests {
        readonly StowageOptionsValidator validator = new();

        [Test]
        public void Validate_CorrectOptions_Succeeds_Test() {
            Assert.That(validator.Validate(null, new StowageOptions { AdminPassword = "correct horse" }).Succeeded, Is.True);
        }

        [Test]
        public void Validate_EmptyAdminPassword_Fails_Test() {
            Assert.That(
                validator.Validate(null, new StowageOptions()).Failures,
                Is.EqualTo(new[] { "Не задан STOWAGE_ADMIN_PASSWORD." }));
        }

        [TestCase("775", true)]
        [TestCase("0775", false)]
        [TestCase("778", false)]
        [TestCase("rwx", false)]
        [TestCase("", false)]
        public void Validate_DirectoryMode_AcceptsOnlyThreeOctalDigits_Test(string mode, bool valid) {
            StowageOptions options = new() { AdminPassword = "correct horse", DirectoryMode = mode };

            Assert.That(validator.Validate(null, options).Succeeded, Is.EqualTo(valid));
        }

        [Test]
        public void Validate_InvalidFileMode_ReportsFileMode_Test() {
            StowageOptions options = new() { AdminPassword = "correct horse", FileMode = "66" };

            Assert.That(
                validator.Validate(null, options).Failures,
                Is.EqualTo(new[] { "STOWAGE_FILE_MODE должен состоять из трёх восьмеричных цифр, например 664." }));
        }
    }
}
