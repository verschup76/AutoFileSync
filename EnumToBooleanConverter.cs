using System;
using System.Globalization;
using System.Windows.Data;

namespace AutoFileSync {
    /// <summary>
    /// Binds a RadioButton's IsChecked to an enum property.
    /// Works with ConverterParameter passed as the actual enum (x:Static)
    /// or as a string ("Copy"/"Move").
    /// </summary>
    public sealed class EnumToBooleanConverter : IValueConverter {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) {
            if (value == null || parameter == null) return false;

            // If parameter is already the enum instance, compare directly.
            if (parameter.GetType().IsEnum)
                return value.Equals(parameter);

            // Otherwise compare names case-insensitively.
            var enumName = Enum.GetName(value.GetType(), value);
            return enumName?.Equals(parameter.ToString(), StringComparison.OrdinalIgnoreCase) == true;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) {
            if (value is bool isChecked && isChecked) {
                // If parameter is already an enum value, return it.
                if (parameter != null && parameter.GetType().IsEnum)
                    return parameter;

                // Else parse from string into the enum type of the target property.
                var name = parameter?.ToString() ?? string.Empty;
                return Enum.Parse(targetType, name, ignoreCase: true);
            }
            return Binding.DoNothing;
        }
    }
}
