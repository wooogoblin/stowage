using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Stowage.Service.Configuration {
    public partial class StowageOptionsValidator : IValidateOptions<StowageOptions> {
        public ValidateOptionsResult Validate(string? name, StowageOptions options) {
            List<string> failures = [];
            if(string.IsNullOrEmpty(options.AdminPassword)) {
                failures.Add("Не задан STOWAGE_ADMIN_PASSWORD.");
            }

            if(!ModePattern().IsMatch(options.DirectoryMode)) {
                failures.Add("STOWAGE_DIRECTORY_MODE должен состоять из трёх восьмеричных цифр, например 775.");
            }

            if(!ModePattern().IsMatch(options.FileMode)) {
                failures.Add("STOWAGE_FILE_MODE должен состоять из трёх восьмеричных цифр, например 664.");
            }

            return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
        }

        [GeneratedRegex("^[0-7]{3}$")]
        private static partial Regex ModePattern();
    }
}
