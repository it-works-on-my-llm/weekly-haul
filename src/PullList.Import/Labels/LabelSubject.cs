using System.Collections.ObjectModel;
using PullList.Core;

namespace PullList.Import;

/// <summary>
/// What the importer knows about one item, as the label rules see it: text
/// fields, GCD ids, format, language and facts. Null text, an empty id list
/// and a null language mean unknown.
/// </summary>
/// <remarks>
/// <para>
/// Immutable: each <c>With</c> method returns a new subject and leaves the
/// old one as it was, and <see cref="Language"/> can only be set while the
/// subject is created. So a subject can be shared with matchers on any thread.
/// Copying is cheap, because there are only a few fields of each kind.
/// </para>
/// <para>
/// Each id field holds a set: in the GCD an issue can carry several brand
/// emblems (<c>gcd_issue_brand_emblem</c>) and a brand can belong to several
/// brand groups (<c>gcd_brand_emblem_group</c>). Most sets hold one id.
/// </para>
/// </remarks>
public sealed class LabelSubject
{
    private static readonly int TextCount = Enum.GetValues<TextField>().Length;
    private static readonly int IdCount = Enum.GetValues<IdField>().Length;
    private static readonly int FactCount = Enum.GetValues<Fact>().Length;

    private readonly string?[] _text;
    private readonly ReadOnlyCollection<long>[] _ids;

    // One bit per Fact, so at most 64 facts; a test guards the limit.
    private readonly ulong _facts;

    /// <summary>A subject that knows only its format.</summary>
    public LabelSubject(Format format)
    {
        Format = format;
        _text = new string?[TextCount];
        _ids = [.. Enumerable.Repeat(ReadOnlyCollection<long>.Empty, IdCount)];
    }

    private LabelSubject(LabelSubject from, string?[] text, ReadOnlyCollection<long>[] ids, ulong facts)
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

    /// <summary>The field's GCD ids in the order they were added, without duplicates; empty when unknown.</summary>
    public IReadOnlyList<long> Ids(IdField field)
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

    /// <summary>
    /// A copy with <paramref name="field"/>'s ids replaced by <paramref name="ids"/>,
    /// keeping their order and dropping repeats; no ids means unknown. Every id must be above 0.
    /// </summary>
    public LabelSubject WithIds(IdField field, IEnumerable<long> ids)
    {
        int index = Check((int)field, IdCount);
        ArgumentNullException.ThrowIfNull(ids);
        var set = new List<long>();
        foreach (long id in ids)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id, nameof(ids));

            // Sets hold one id or a few, so a scan beats hashing.
            if (!set.Contains(id))
            {
                set.Add(id);
            }
        }

        ReadOnlyCollection<long>[] copy = [.. _ids];
        copy[index] = set.Count == 0 ? ReadOnlyCollection<long>.Empty : set.AsReadOnly();
        return new LabelSubject(this, _text, copy, _facts);
    }

    /// <summary>A copy with <paramref name="id"/> added to <paramref name="field"/>'s ids, unless already there. It must be above 0.</summary>
    public LabelSubject WithId(IdField field, long id)
    {
        return WithIds(field, [.. Ids(field), id]);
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
