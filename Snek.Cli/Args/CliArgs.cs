using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Snek.Core;
using Snek.Core.Extensions;
using Snek.Core.Settings;

namespace Snek.Cli.Args;

public class CliArgs
{
    public CliGameSettings GameSettings { get; } = CliGameSettings.Default;
    public bool RequiresHelp { get; private set; }
    public CliHelpInfo HelpInfo { get; private set; }
    public List<string> Errors { get; } = [];
    public bool HasError => !Errors.IsEmpty;

    public CliArgs(string[] args)
    {
        var argProps = GetArgProps();

        HelpInfo = GetHelpInfo(argProps);

        if (args.Any(a => a == CliHelpInfo.FullName || a == CliHelpInfo.ShortName))
        {
            RequiresHelp = true;
            return;
        }

        for (int i = 0; i < args.Length; i++)
        {
            var name = args[i];
            var value = i + 1 < args.Length ? args[i + 1] : null;

            var (argProp, attr) = argProps.FirstOrDefault(a => a.attr.FullName == name || a.attr.ShortNames.Any(shortName => shortName == name));

            if (attr == null)
            {
                Errors.Add($"Unknown argument: {name}");
                return;
            }

            // Boolean args can be used as flags: `-i` on its own means `-i true`.
            // Only consume the next arg as the value if it's an explicit true/false.
            if (argProp.PropertyType == typeof(bool) && !bool.TryParse(value, out _))
            {
                argProp.SetValue(GameSettings, true);
                continue;
            }

            i++; // the next arg was consumed as this arg's value

            var validation = attr.Validate(argProp, value);

            if (!validation.Valid)
            {
                Errors.Add($"Invalid value for argument {name}: {value}");
                return;
            }

            argProp.SetValue(GameSettings, validation.Value);
        }
    }

    private CliHelpInfo GetHelpInfo(IEnumerable<(PropertyInfo argProp, CliArgAttribute attr)> argProps)
    {
        var helpInfo = new CliHelpInfo();
        foreach (var (argProp, attr) in argProps)
        {
            var description = GetDescription(argProp);
            var typeInfo = GetTypeInfo(argProp);

            var cliArg = new CliArgHelpInfo(attr.FullName, attr.ShortNames, description)
            {
                Default = GetDefault(argProp),
                Type = typeInfo.Type,
                Validation = typeInfo.Validation,
                AllowedValues = typeInfo.AllowedValues
            };

            helpInfo.Add(cliArg);
        }

        return helpInfo;
    }

    private string? GetDefault(PropertyInfo prop)
        => prop.GetValue(GameSettings)?.ToString();

    private static string GetDescription(MemberInfo prop)
        => prop.GetCustomAttribute<DescriptionAttribute>()?.Description
        ?? throw new InvalidDataException("A description is required for all CLI args");

    private static CliArgTypeDefinition GetTypeInfo(PropertyInfo argProp)
    {
        if (argProp.PropertyType.IsEnum)
        {
            return GetEnumTypeInfo(argProp.PropertyType);
        }
        else if (argProp.PropertyType == typeof(int))
        {
            return GetNumberTypeInfo(argProp);
        }
        else if (argProp.PropertyType == typeof(bool))
        {
            return GetBoolTypeInfo(argProp);
        }
        throw new NotImplementedException($"Unsupported type ${argProp.PropertyType} for CliArgAttribute");
    }

    private static CliArgTypeDefinition GetBoolTypeInfo(PropertyInfo _)
        => new("Boolean", "True, False");

    private static CliArgTypeDefinition GetNumberTypeInfo(PropertyInfo argProp)
    {
        var type = "Number";
        var validation = "";

        var range = argProp.GetCustomAttribute<RangeAttribute>();
        if (range != null)
        {
            validation = $"min {range.Minimum}, max {range.Maximum}";
        }
        return new(type, validation);
    }

    /// <summary>
    /// Maps an enum property type to the generic <see cref="GetEnumTypeInfo{TEnum}"/>, so the enum type
    /// is known at compile time and the trimmer preserves the fields (and their descriptions) we read.
    /// Any new enum used as a CLI arg needs to be added here.
    /// </summary>
    private static CliArgTypeDefinition GetEnumTypeInfo(Type enumType) => enumType switch
    {
        _ when enumType == typeof(WallCollisionBehavior) => GetEnumTypeInfo<WallCollisionBehavior>(),
        _ => throw new NotImplementedException($"Unsupported enum type {enumType} for CliArgAttribute"),
    };

    private static CliArgTypeDefinition GetEnumTypeInfo<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] TEnum>()
        where TEnum : struct, Enum
    {
        var allowedValues = Enum.GetValues<TEnum>().Select(value =>
        {
            var name = value.ToString();
            var field = typeof(TEnum).GetField(name, BindingFlags.Public | BindingFlags.Static)!;
            return (name, description: GetDescription(field));
        }).ToList();

        return new("Enum", string.Join(", ", allowedValues.Select(v => v.name)), allowedValues);
    }

    private static IEnumerable<(PropertyInfo argProp, CliArgAttribute attr)> GetArgProps()
    {
        var flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.SetProperty;

        return typeof(CliGameSettings).GetProperties(flags)
            .Select(argProp => (argProp, attr: argProp.GetCustomAttribute<CliArgAttribute>()))
            .Where(value => value.attr != null)!;
    }
}