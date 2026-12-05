using PullList.Core;

namespace PullList.Import.Tests;

public sealed class LabelSubjectTests
{
    [Fact]
    public void Text_is_stored_normalized()
    {
        var subject = new LabelSubject(Format.SingleIssue)
            .WithText(TextField.SeriesName, "  The  \u201CZorbo\u201D   Quarterly ")
            .WithText(TextField.IssueTitle, "Kip\u2019s\tBIG\nDay");

        Assert.Equal("the \"zorbo\" quarterly", subject.Text(TextField.SeriesName));
        Assert.Equal("kip's big day", subject.Text(TextField.IssueTitle));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    [InlineData(null)]
    public void Blank_text_is_stored_as_unknown(string? value)
    {
        var subject = new LabelSubject(Format.SingleIssue).WithText(TextField.IssueNotes, value);

        Assert.Null(subject.Text(TextField.IssueNotes));
    }

    [Fact]
    public void Fields_never_set_are_unknown()
    {
        var subject = new LabelSubject(Format.Magazine);

        Assert.All(Enum.GetValues<TextField>(), field => Assert.Null(subject.Text(field)));
        Assert.All(Enum.GetValues<IdField>(), field => Assert.Empty(subject.Ids(field)));
        Assert.All(Enum.GetValues<Fact>(), fact => Assert.False(subject.Has(fact)));
        Assert.Null(subject.Language);
        Assert.Equal(Format.Magazine, subject.Format);
    }

    [Fact]
    public void Ids_facts_and_language_are_kept()
    {
        var subject = new LabelSubject(Format.CollectedEdition) { Language = new LanguageCode("fr") }
            .WithId(IdField.BrandId, 7)
            .WithId(IdField.SeriesId, 900_001)
            .WithFact(Fact.Indexed)
            .WithFact(Fact.PriceIsFree);

        Assert.Equal([7], subject.Ids(IdField.BrandId));
        Assert.Equal([900_001], subject.Ids(IdField.SeriesId));
        Assert.Empty(subject.Ids(IdField.PublisherId));
        Assert.Equal([Fact.Indexed, Fact.PriceIsFree], Enum.GetValues<Fact>().Where(subject.Has));
        Assert.Equal(new LanguageCode("fr"), subject.Language);
        Assert.Equal(Format.CollectedEdition, subject.Format);
    }

    [Fact]
    public void A_built_subject_never_changes()
    {
        var built = new LabelSubject(Format.SingleIssue) { Language = new LanguageCode("en") }
            .WithText(TextField.SeriesName, "Zorbo")
            .WithId(IdField.BrandId, 7);

        var changed = built
            .WithText(TextField.SeriesName, "Other")
            .WithText(TextField.IssueTitle, "New")
            .WithIds(IdField.BrandId, [8])
            .WithFact(Fact.Indexed);

        Assert.Equal(("zorbo", null, 7L, false), (built.Text(TextField.SeriesName), built.Text(TextField.IssueTitle), built.Ids(IdField.BrandId).Single(), built.Has(Fact.Indexed)));
        Assert.Equal(("other", "new", 8L, true), (changed.Text(TextField.SeriesName), changed.Text(TextField.IssueTitle), changed.Ids(IdField.BrandId).Single(), changed.Has(Fact.Indexed)));
        Assert.Equal(new LanguageCode("en"), changed.Language);
    }

    [Fact]
    public void Unknown_fields_and_facts_are_refused()
    {
        var subject = new LabelSubject(Format.SingleIssue);

        Assert.Throws<ArgumentOutOfRangeException>(() => subject.Text((TextField)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => subject.WithId((IdField)(-1), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => subject.Has((Fact)99));
    }

    [Fact]
    public void Facts_fit_in_the_64_bit_storage()
    {
        const int Limit = 64;
        int count = Enum.GetValues<Fact>().Length;

        Assert.True(count <= Limit, $"Fact has {count} members, but LabelSubject stores facts in {Limit} bits; grow the storage before adding more.");
    }

    [Fact]
    public void Ids_form_a_set_in_the_order_added()
    {
        var subject = new LabelSubject(Format.SingleIssue)
            .WithId(IdField.BrandId, 9)
            .WithId(IdField.BrandId, 7)
            .WithId(IdField.BrandId, 9);

        Assert.Equal([9, 7], subject.Ids(IdField.BrandId));
        Assert.Equal([5, 3], subject.WithIds(IdField.BrandId, [5, 3, 5]).Ids(IdField.BrandId));
        Assert.Empty(subject.WithIds(IdField.BrandId, []).Ids(IdField.BrandId));
        Assert.Empty(subject.Ids(IdField.BrandGroupId));
        Assert.Equal([9, 7], subject.Ids(IdField.BrandId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Ids_must_be_above_zero(long id)
    {
        var subject = new LabelSubject(Format.SingleIssue);

        Assert.Throws<ArgumentOutOfRangeException>(() => subject.WithId(IdField.BrandId, id));
        Assert.Throws<ArgumentOutOfRangeException>(() => subject.WithIds(IdField.BrandId, [4, id]));
    }
}
