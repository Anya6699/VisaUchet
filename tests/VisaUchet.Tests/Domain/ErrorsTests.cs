namespace VisaUchet.Tests.Domain;

public class ValidationResultTests
{
    [Fact]
    public void Constructor_NewResult_IsValid()
    {
        var result = new ValidationResult();

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Add_Error_MakesResultInvalid()
    {
        var result = new ValidationResult();

        result.Add("Field", "Сообщение");

        Assert.False(result.IsValid);
        Assert.Equal(new FieldError("Field", "Сообщение"), Assert.Single(result.Errors));
    }

    [Fact]
    public void Require_ConditionTrue_AddsNothing()
    {
        var result = new ValidationResult();

        result.Require(true, "Field", "Сообщение");

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Require_ConditionFalse_AddsError()
    {
        var result = new ValidationResult();

        result.Require(false, "Field", "Сообщение");

        Assert.Equal("Field", Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void ThrowIfInvalid_Valid_DoesNotThrow() => new ValidationResult().ThrowIfInvalid();

    [Fact]
    public void ThrowIfInvalid_Invalid_ThrowsWithAllErrors()
    {
        var result = new ValidationResult();
        result.Add("A", "Первая");
        result.Add("B", "Вторая");

        var error = Assert.Throws<DomainException>(result.ThrowIfInvalid);

        Assert.Equal(2, error.Errors.Count);
        Assert.Equal("Первая; Вторая", error.Message);
    }
}

public class DomainExceptionTests
{
    [Fact]
    public void Constructor_Message_CreatesErrorWithoutField()
    {
        var error = new DomainException("Ошибка");

        Assert.Equal("Ошибка", error.Message);
        Assert.Equal(string.Empty, Assert.Single(error.Errors).Field);
    }

    [Fact]
    public void Constructor_FieldErrors_KeepsListAndJoinsMessages()
    {
        var error = new DomainException([new FieldError("A", "Раз"), new FieldError("B", "Два")]);

        Assert.Equal("Раз; Два", error.Message);
        Assert.Equal("B", error.Errors[1].Field);
    }

    [Fact]
    public void FieldError_SameValues_AreEqual() => Assert.Equal(new FieldError("A", "B"), new FieldError("A", "B"));
}

public class CommentRulesTests
{
    [Theory]
    [InlineData(ApplicationStatus.Returned)]
    [InlineData(ApplicationStatus.Cancelled)]
    public void Check_RequiredAndMissing_ReturnsError(ApplicationStatus status)
    {
        var result = CommentRules.Check(status, null);

        Assert.Equal(CommentRules.Field, Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void Check_RequiredMinimumLength_IsValid() =>
        Assert.True(CommentRules.Check(ApplicationStatus.Returned, new string('а', DomainConstants.CommentMinLength)).IsValid);

    [Fact]
    public void Check_RequiredOneCharShort_ReturnsError() =>
        Assert.False(CommentRules.Check(ApplicationStatus.Returned, new string('а', DomainConstants.CommentMinLength - 1)).IsValid);

    [Fact]
    public void Check_SpacesAreNotCounted_ReturnsError() =>
        Assert.False(CommentRules.Check(ApplicationStatus.Returned, "   короткий   ").IsValid);

    [Fact]
    public void Check_NotRequiredAndEmpty_IsValid() => Assert.True(CommentRules.Check(ApplicationStatus.InReview, null).IsValid);

    [Fact]
    public void Check_TooLong_ReturnsErrorForAnyStatus() =>
        Assert.False(CommentRules.Check(ApplicationStatus.InReview, new string('а', DomainConstants.CommentMaxLength + 1)).IsValid);

    [Fact]
    public void Check_MaximumLength_IsValid() =>
        Assert.True(CommentRules.Check(ApplicationStatus.Cancelled, new string('а', DomainConstants.CommentMaxLength)).IsValid);
}
