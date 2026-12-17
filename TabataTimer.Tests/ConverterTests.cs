using System.Globalization;
using System.Windows;
using System.Windows.Data;
using TabataTimer.Converters;
using TabataTimer.Models;

namespace TabataTimer.Tests;

public class ConverterTests
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    [Theory]
    [InlineData(true, null, Visibility.Visible)]
    [InlineData(false, null, Visibility.Collapsed)]
    [InlineData(true, "Invert", Visibility.Collapsed)]
    [InlineData(false, "invert", Visibility.Visible)]
    public void BoolToVisibility_ConvertsAndInverts(bool value, string? parameter, Visibility expected)
    {
        var result = new BoolToVisibilityConverter().Convert(value, typeof(Visibility), parameter!, Culture);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void BoolToVisibility_NonBoolIsCollapsed()
    {
        var result = new BoolToVisibilityConverter().Convert("yes", typeof(Visibility), null!, Culture);

        Assert.Equal(Visibility.Collapsed, result);
    }

    [Theory]
    [InlineData(CallOutMode.Follow, "Follow", true)]
    [InlineData(CallOutMode.Random, "Follow", false)]
    public void EnumToBool_ConvertsMatchingValueToTrue(CallOutMode value, string parameter, bool expected)
    {
        var result = new EnumToBoolConverter().Convert(value, typeof(bool), parameter, Culture);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void EnumToBool_ConvertBack_CheckedReturnsEnumValue()
    {
        var result = new EnumToBoolConverter().ConvertBack(true, typeof(CallOutMode), "Repeat", Culture);

        Assert.Equal(CallOutMode.Repeat, result);
    }

    [Fact]
    public void EnumToBool_ConvertBack_UncheckedDoesNothing()
    {
        var result = new EnumToBoolConverter().ConvertBack(false, typeof(CallOutMode), "Repeat", Culture);

        Assert.Same(Binding.DoNothing, result);
    }
}
