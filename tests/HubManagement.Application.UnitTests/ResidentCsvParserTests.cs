using HubManagement.Application.HubResidents.Services;

namespace HubManagement.Application.UnitTests;

public sealed class ResidentCsvParserTests
{
    [Fact]
    public void Parse_ReadsRequiredColumns()
    {
        const string csv = """
            fullName,phone,towerWing,flatNumber,isMember
            Asha Rao,9876543210,A,101,true
            """;

        var (rows, error) = ResidentCsvParser.Parse(csv);

        Assert.Null(error);
        Assert.Single(rows);
        Assert.Equal("Asha Rao", rows[0].FullName);
        Assert.Equal("9876543210", rows[0].Phone);
        Assert.Equal("101", rows[0].FlatNumber);
        Assert.True(rows[0].IsMember);
    }

    [Fact]
    public void Parse_RejectsMissingHeader()
    {
        var (rows, error) = ResidentCsvParser.Parse("Asha Rao,9876543210,A,101");

        Assert.Empty(rows);
        Assert.Equal("CSV header must include fullName, phone, towerWing, and flatNumber.", error);
    }

    [Fact]
    public void Parse_RejectsEmptyFile()
    {
        var (rows, error) = ResidentCsvParser.Parse("   ");

        Assert.Empty(rows);
        Assert.Equal("CSV file is empty.", error);
    }
}
