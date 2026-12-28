using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Simulation.Tests;

public class NumberTextsTests
{
    [Theory]
    [InlineData(1_000, "1,000")]
    [InlineData(99_999.9, "99,999")]
    [InlineData(140_625, "140.6K")]
    [InlineData(999_999, "999.9K")]
    [InlineData(1_000_000, "1M")]
    [InlineData(7_420_000, "7.42M")]
    [InlineData(1_470_000_000, "1.47B")]
    [InlineData(2_050_000_000_000, "2.05T")]
    [InlineData(4_600_000_000, "4.6B")]
    [InlineData(3_400_000_000, "3.4B")]
    [InlineData(5e40, "5.00e40")]
    public void ParametersAreShortened(double parameters, string expected)
    {
        Assert.Equal(expected, NumberTexts.Parameters(parameters));
    }

    [Theory]
    [InlineData(0, "0 KB")]
    [InlineData(10_000, "10 MB")]
    [InlineData(37_500, "37.5 MB")]
    [InlineData(140_625, "141 MB")]
    [InlineData(999_900, "1 GB")]
    [InlineData(1_977_539, "1.98 GB")]
    [InlineData(20.6e9, "20.6 TB")]
    [InlineData(3.2e12, "3.2 PB")]
    public void OneParameterNeedsOneKilobyte(double parameters, string expected)
    {
        Assert.Equal(expected, NumberTexts.Memory(parameters));
    }
}
