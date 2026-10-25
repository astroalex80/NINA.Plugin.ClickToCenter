using System.Globalization;
using System.Windows.Controls;

namespace NINA.Plugin.ClickToCenter.ClickToCenterSequenceItems {
    public class IntValidationRule : ValidationRule {
        public override ValidationResult Validate(object value, CultureInfo cultureInfo) {
            string text = value?.ToString();

            return string.IsNullOrWhiteSpace(text) || int.TryParse(text, out _)
                ? ValidationResult.ValidResult
                : new ValidationResult(false, "Please enter a valid number.");
        }
    }

}