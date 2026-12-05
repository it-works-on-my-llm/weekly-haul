using PullList.Core;

namespace PullList.Import;

/// <summary>
/// What the importer knows about one item, as the label rules see it: text
/// fields, GCD ids, format, language and facts. Null means unknown.
/// </summary>
/// <remarks>
/// Immutable: each <c>With</c> method returns a new subject and leaves the
/// old one as it was, and <see cref="Language"/> can only be set while the
/// subject is created. So a subject can be shared with matchers on any thread.
/// Copying is cheap, because there are only a few fields of each kind.
/// </remarks>
public sealed class LabelSubject
{
    private static readonly int TextCount = Enum.GetValues<TextField>().Length;
    private static readonly int IdCount = Enum.GetValues<IdField>().Length;
    private static readonly int FactCount = Enum.GetValues<Fact>().Length;

    private readonly string?[] _text;
    private readonly long?[] _ids;

    // One bit per Fact, so at most 64 facts; a test guards the limit.
    private readonly ulong _facts;

    /// <summary>A subject that knows only its format.</summary>
    public LabelSubject(Format format)
    {
        Format = format;
        _text = new string?[TextCount];
        _ids = new long?[IdCount];
    }

    private LabelSubject(LabelSubject from, string?[] text, long?[] ids, ulong facts)
    {
        Format = from.Format;
        Language = from.Language;
        _text = text;
        _ids = ids;
        _facts = facts;
    }

    public Format Format { get; }

    /// <summary>The item's language; null when unknown.</summary>
    public LanguageCode? Language { get; init; }

    /// <summary>The field's text in normalized form (see <see cref="LabelText.Normalize"/>); null when unknown or blank.</summary>
    public string? Text(TextField field)
    {
        return _text[Check((int)field, TextCount)];
    }

    /// <summary>The field's GCD id; null when unknown.</summary>
    public long? Id(IdField field)
    {
        return _ids[Check((int)field, IdCount)];
    }

    /// <summary>Whether the importer found <paramref name="fact"/> true for the item.</summary>
    public bool Has(Fact fact)
    {
        return (_facts & Bit(fact)) != 0;
    }

    /// <summary>A copy with <paramref name="field"/> set to <paramref name="value"/>, normalized; null or blank text means unknown.</summary>
    public LabelSubject WithText(TextField field, string? value)
    {
        string?[] copy = [.. _text];
        string normal = value is null ? "" : LabelText.Normalize(value);
        copy[Check((int)field, TextCount)] = normal.Length == 0 ? null : normal;
        return new LabelSubject(this, copy, _ids, _facts);
    }

    /// <summary>A copy with <paramref name="field"/> set to <paramref name="id"/>; null means unknown.</summary>
    public LabelSubject WithId(IdField field, long? id)
    {
        long?[] copy = [.. _ids];
        copy[Check((int)field, IdCount)] = id;
        return new LabelSubject(this, _text, copy, _facts);
    }

    /// <summary>A copy with <paramref name="fact"/> true.</summary>
    public LabelSubject WithFact(Fact fact)
    {
        return new LabelSubject(this, _text, _ids, _facts | Bit(fact));
    }

    private static ulong Bit(Fact fact)
    {
        return 1UL << Check((int)fact, FactCount);
    }

    private static int Check(int index, int count)
    {
        return (uint)index < (uint)count ? index : throw new ArgumentOutOfRangeException(nameof(index), index, "Not a known field or fact.");
    }
}
