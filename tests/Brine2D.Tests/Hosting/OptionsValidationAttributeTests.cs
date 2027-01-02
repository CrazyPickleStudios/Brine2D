using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Brine2D.Hosting;

namespace Brine2D.Tests.Hosting;

/// <summary>
/// Validation is written by hand so it works without reflection. These tests read the attributes on
/// the options classes and check that every declared limit is enforced with its declared message.
/// </summary>
public class OptionsValidationAttributeTests
{
    private static readonly string[] Sections = ["", "Window", "Assets", "Rendering", "ECS", "Audio"];

    public static TheoryData<string, string, bool> DeclaredLimits
    {
        get
        {
            var data = new TheoryData<string, string, bool>();
            foreach (var section in Sections)
            {
                var type = section.Length == 0
                    ? typeof(Brine2DOptions)
                    : typeof(Brine2DOptions).GetProperty(section)!.PropertyType;

                foreach (var property in type.GetProperties())
                {
                    if (property.GetCustomAttribute<RangeAttribute>() is null)
                        continue;

                    data.Add(section, property.Name, false);
                    data.Add(section, property.Name, true);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(DeclaredLimits))]
    public void Validate_EnforcesEveryRangeAttribute(string section, string propertyName, bool aboveMaximum)
    {
        var options = new Brine2DOptions();
        var target = section.Length == 0
            ? options
            : typeof(Brine2DOptions).GetProperty(section)!.GetValue(options)!;
        var property = target.GetType().GetProperty(propertyName)!;
        var range = property.GetCustomAttribute<RangeAttribute>()!;
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

        var limit = Convert.ToDouble(aboveMaximum ? range.Maximum : range.Minimum);
        if (aboveMaximum && limit >= int.MaxValue)
            return; // Nothing above it to try.

        // The limit itself is accepted.
        property.SetValue(target, Convert.ChangeType(limit, type));
        var atLimit = Record.Exception(options.Validate);
        Assert.DoesNotContain(range.ErrorMessage!, atLimit?.Message ?? "");

        // One past it is rejected with the attribute's message.
        options = new Brine2DOptions();
        target = section.Length == 0
            ? options
            : typeof(Brine2DOptions).GetProperty(section)!.GetValue(options)!;
        property.SetValue(target, Convert.ChangeType(limit + (aboveMaximum ? 1 : -1), type));

        var ex = Assert.Throws<GameConfigurationException>(options.Validate);
        var prefix = section.Length == 0 ? "" : $"{section}: ";
        Assert.Contains(prefix + range.ErrorMessage, ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WindowTitleMissing_Throws(string title)
    {
        var options = new Brine2DOptions();
        options.Window.Title = title;

        var ex = Assert.Throws<GameConfigurationException>(options.Validate);

        Assert.Contains("Window: The Title field is required.", ex.Message);
    }
}
