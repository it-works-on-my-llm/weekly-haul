# Writing label rules

This page is for anyone who wants to write their own label rules file. You don't need to know C#; a text editor is enough.

## Labels and rules

A **label** is a tag on a comic, such as "Promo or giveaway" or "Vertigo". There are two kinds:

- **content** labels say what an item is (a catalog, a reprint edition, a kids' magazine);
- **imprint** labels say which line it came out under.

Labels decide what a shelf profile can show or hide. For example, a profile can hide everything labelled `promo`.

A **rule** says when a label applies: "label it `promo` when the series name contains *Free Comic Book Day*". Weekly Haul ships its labels in [`rules/labels.json`](../rules/labels.json). Rules for those labels arrive in later changes.

## The file

A rules file is JSON, and `//` and `/* */` comments are allowed. It has four parts:

| Part | Required | What it holds |
|---|---|---|
| `format` | yes | Always `1` for now. |
| `labels` | no | The labels this file defines: `id`, `name` and `kind` (`content` or `imprint`). |
| `rules` | no | The rules: `id`, `label`, `description`, `when` and optionally `unless`. |
| `disable` | no | Ids of rules to turn off. |

Here's a complete small file:

```jsonc
{
  "format": 1,
  "labels": [
    { "id": "promo", "name": "Promo or giveaway", "kind": "content" }
  ],
  "rules": [
    {
      "id": "promo-fcbd",
      "label": "promo",
      "description": "Free Comic Book Day editions",
      "when": { "field": "series.name", "contains": ["free comic book day"] },
      "unless": { "fact": "has-comic-story" }
    }
  ],
  "disable": []
}
```

A rule applies its label when `when` holds and `unless` (if there is one) doesn't. A rule's `label` must be defined in the same file.

Every `id` (label or rule) uses 1 to 64 lowercase letters, digits and single hyphens. It starts with a letter and doesn't end with a hyphen, as in `promo-fcbd`. Ids must be unique within the file. A label `name` is 1 to 100 characters, and a rule `description` is 1 to 200.

## Conditions

`when` and `unless` each hold one condition. A condition is an object with exactly one shape:

| Shape | Example | Holds when |
|---|---|---|
| `all` | `{ "all": [ {…}, {…} ] }` | every condition in the list holds |
| `any` | `{ "any": [ {…}, {…} ] }` | at least one does |
| `not` | `{ "not": {…} }` | the condition inside doesn't |
| `field` | `{ "field": "issue.title", "contains": ["preview"] }` | the field passes the test (see below) |
| `format` | `{ "format": ["magazine"] }` | the item has one of these formats |
| `language` | `{ "language": ["en", "fr"] }` | the item is in one of these languages (2 or 3 lowercase letters) |
| `fact` | `{ "fact": "price-is-free" }` | the importer found this fact true for the item |

### Field tests

A `field` condition takes exactly one test:

- `equals`: the whole field is one of the listed values;
- `contains`: the field contains one of them;
- `startsWith`: the field starts with one of them;
- `matches`: the field matches one pattern (a single string, not a list);
- `in`: an id field: the item has one of the listed GCD ids (whole numbers above 0). An issue can have several brands and brand groups.

`equals`, `contains`, `startsWith` and `matches` work on **text fields**:

`series.name`, `series.notes`, `series.format`, `series.publishing-format`, `issue.number`, `issue.title`, `issue.variant-name`, `issue.notes`, `issue.price`, `brand.name`

`in` works on **id fields**:

`issue.id`, `series.id`, `publisher.id`, `brand.id`, `brand-group.id`, `indicia-publisher.id`

When an item has several ids for a field, `in` holds if any of them is listed, so `not` around it holds only when none of them is.

### Formats and facts

Format names: `single-issue`, `collected-edition`, `magazine`, `graphic-novel`. Annuals and prestige books count as `single-issue`.

Facts:

- `indexed`: the GCD marks the issue fully indexed (only its top level, "full", counts);
- `has-comic-story`: it has at least one comic story (photo stories count);
- `only-non-story-content`: it's fully indexed, has no comic story, and has at least one content sequence such as an article, profile, illustration, pin-up, cover gallery, preview or letters page (covers, ads, credits and contents pages don't count);
- `all-comic-stories-reprinted`: every comic story in it is a reprint and the reprints fill at least half its pages. A reprint of something dated after the issue, or a translation, doesn't count. If page counts are missing, the fact isn't set;
- `price-is-free`: its price contains "0.00 free" in any case or spacing, or one of its parts is just "free", or it has at least one amount and every amount is zero;
- `price-is-empty`: no price is recorded (missing or blank; "[none]" counts as a recorded price).

The importer works facts out for each item. That part arrives in later changes, so for now facts are checked for spelling only.

## How text is compared

Text is compared in a normalized form: lowercase, curly quotes and apostrophes made straight, and runs of spaces made one space, with no spaces at the ends. Write your values and patterns in that form, for example `"kids' comics"`, not `"Kids’  Comics"`. Values you give for `equals`, `contains` and `startsWith` are normalized for you, but patterns aren't changed. Patterns also ignore case.

Patterns use .NET's linear-time engine, so no file can make an import hang. Backreferences, lookarounds and atomic groups aren't supported, and a pattern that needs them is reported as a mistake.

## Limits

- A file is at most 4 MiB.
- At most 500 labels, 10,000 rules and 10,000 `disable` entries.
- An `all` or `any` lists 1 to 100 conditions.
- A list of values, formats or languages has 1 to 500 entries; a list of ids has 1 to 10,000.
- Each value or pattern is 1 to 500 characters.
- Conditions nest at most 16 deep.

## When something's wrong

A file with any mistake isn't used at all, and every mistake is reported, not just the first. Each one names the file and a path to the spot:

- `$` means the whole file, for example when it isn't valid JSON or `format` is missing;
- other paths point inside it, such as `rules[3].when.all[1]` (the second condition in the `all` of the fourth rule; counting starts at 0).

Long values quoted in a message are cut to 80 characters, followed by `…`.

## Your own rules file (planned)

Loading your own rules file from the data folder is planned ([#126](https://github.com/it-works-on-my-llm/weekly-haul/issues/126)). It will be able to add labels and rules and, with `disable`, turn off shipped rules. `disable` is already read and checked, but it doesn't do anything yet.
