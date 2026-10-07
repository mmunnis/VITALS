# VITALS sub-project 4a-2: search, the query, ranking and the API. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The second half of sub-project 4a (spec 4 section 3 "4a", sections 4, 5, 6 and 8), on the index plan 4a-1 built: searching it. A query is plain words, "quoted phrases" and -excluded words, and nothing else in it means anything. Host names, DNS aliases, IP addresses, KB numbers (`KB-0031`, `kb31`) and certificate thumbprints are matched exactly and rank first; otherwise Lucene's BM25 ranks with the spec 1 boosts (a system's name or alias ×10, a knowledge entry's title ×6, a component's name ×5, short values ×2, long text and attachment text ×1), and typos and partial words are forgiven from four letters. Results come with filters (kind, type, class, template, owner, environment, archived) and their counts, a page at a time, each hit with its record, where it matched, an escaped snippet with the matches marked, and why it ranked. `GET search` and `GET search/quick` answer every reader from the server's own index, with a rate limit of their own; `POST search/rebuild` lets an Administrator have every server rebuild. Tests run two servers on one database, rebuild and recover them, check that a secret value is never indexed, and pin the 50 ms budget. The README and the design log cover all of 4a.

**Architecture:**
- **Search:** `Query/SearchQueryParser` (words, phrases, exclusions; 200 characters, 16 words), `Query/QueryBuilder` (the Lucene query, from analyzed words only), `Query/FilterCollector` (filters and their counts from doc values), `Query/Snippets` (the highlighter, text escaped before matches are marked, and the reason), `Query/SearchRequest` (the request and results), `Index/VitalsSimilarity` (BM25 with each field's average length taken over the documents that have it), `Index/SearchIndex.Query.cs` and `SearchIndex.Quick.cs`.
- **API:** `Endpoints/SearchEndpoints` (`GET search`, `GET search/quick`, `POST search/rebuild`), `Contracts/SearchContracts`, `Search/SearchLabels` (lookup labels and template names for the counts), a search partition in `Http/RequestLimits` (`Api:Limits:SearchRequestsPerWindow`), the `kind` filter's values in the OpenAPI document; the client's types regenerated (no client code).
- **No migration.**

**Tech Stack:** as plan 4a-1, plus Lucene.Net.Highlighter 4.8.0-beta00018 (Apache-2.0), pinned.

**Spec:** spec 4 (`docs/superpowers/specs/2026-10-07-vitals-search-design.md`) sections 3 "4a", 4, 5, 6 and 8; spec 1 section 9. **Earlier plan:** `docs/superpowers/plans/2026-10-07-sub-project-4a-1-text-feed-index.md` (the same branch and pull request). **Samples:** none for 4a; 4b's are in `docs/design-samples/sub-project-4/`.

**Out of scope here:** the Search page and the top bar's box (4b); field prefixes, saved searches, analytics, OCR, per-record permissions (spec 4 section 7).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| `SearchQueryParser`: phrases, exclusions, recognised exact terms, escaping (spec 4 section 4) | Tasks 1 and 2, Decision 58 |
| Quotes find a phrase and `-word` excludes; host names, IP addresses, KB numbers and thumbprints matched exactly, first; typos and partial words forgiven; no field prefixes (spec 4 section 2) | Tasks 1 and 2, Decisions 58 and 59 |
| BM25 with the spec 1 boosts; fuzzy matching (one edit, two from 8 letters) and prefix matching from 4 letters; quoted phrases and `-word`; everything else escaped (spec 4 section 3) | Task 2, Decision 59 |
| A query capped at 200 characters; operators, wildcards and regular expressions never run; limits on terms and fuzzy expansions (spec 4 section 5) | Tasks 1, 2 and 4, Decision 58 |
| A hit: the record (id, name, kind, system, class); where it matched (field key and label, knowledge entry, attachment and page or sheet); an escaped snippet with matches marked; the reason it ranked (spec 4 section 3) | Tasks 2 and 4, Decision 60 |
| Counts per filter value; archived records indexed but left out unless asked for; the `rebuilding` flag (spec 4 sections 3 and 5) | Tasks 2 and 4, Decision 60 |
| Snippets HTML-escaped before matches are marked (spec 4 section 5) | Task 2 |
| `GET search` (Readers) with q, type, class, template, owner, environment, kind, archived, page, pageSize; `GET search/quick` (Readers), up to 3 a group (systems and components, knowledge entries, hosts, attachments); `POST search/rebuild` (Administrators); all in `EndpointProtectionTests` and OpenAPI (spec 4 section 3) | Tasks 3 and 4, Decisions 61 and 62 |
| Searches share the unsafe-request limiter's settings, with a separate limit, and answer 429 (spec 4 section 5) | Task 4, Decision 62 |
| Tests: the parser; ranking cases (name beats long description, alias, KB title high, exact host, IP and KB first); fuzzy and prefix; snippets and escaping; endpoints, roles, filters and counts, paging, quick results, rebuild; two indexers giving the same results; rebuild and catch-up; a corrupt index recovered; the secret-value test; the performance budget (spec 4 section 6) | Tasks 1 to 5, Decision 63 |
| 50 ms for a typical query over 500 systems and 5,000 knowledge entries, pinned by a test (spec 4 section 4) | Task 3, Decision 63 |
| The client's types regenerated; no client UI in 4a (the brief) | Task 4 |
| The README's deployment notes for the index folder; the design log (spec 4 section 8; house rule) | Task 6 |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Sub-project 4a exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plan 4a-1's (48 to 57). Task 6 records Decisions 48 to 64 in `docs/design-log.md`.

58. **The query.** A query is trimmed; longer than 200 characters it is a 400 at `q` (not cut short, as with the lists' filters). It is plain words, "quoted phrases" (an unclosed quote runs to the end) and `-word` or `-"phrase"` exclusions; repeated words count once. Words and phrases past the sixteenth are left out and counted (`ignoredWords`), so a pasted error message still searches. No Lucene syntax is ever parsed: the query is built from the analyzer's words, so `*`, `?`, `~`, `/regex/`, `field:`, `AND`, `OR`, brackets and backslashes are ordinary characters (and mostly not letters or digits, so not words). A query of exclusions only, or of nothing, finds nothing.
59. **Ranking.** Each word is looked for in five fields with their boosts (system names and aliases ×10, knowledge-entry titles ×6, component names and aliases ×5, short values ×2: short descriptions, owners, tags, file names and short field values; long text ×1: long field values, entries' symptoms, cause and solution, attachments' pages). From four letters a word also matches as the start of a longer word (half its weight) and with one typo, or two from eight letters (0.4 of its weight; the first letter must match; two letters swapped count as one typo), each expanding to at most 50 words of the index. A word that is several words to the analyzer (`sqlclus01-n1`, `10.20.30.41`) is a phrase. Each word may also be an exact term (Decision 56's kinds, external ids included), and a hit on one scores a fixed 10,000, so an exact hit ranks above anything else. A hit must match one of one or two words, or at least half of three or more; every quoted phrase; and no exclusion. BM25 counts a match in a long text for less than one in a short text, measuring "long" against the field's average length; that average is taken over the documents that have the field (`VitalsSimilarity`). Lucene 4.8 divides by every document in the index, and in one index of very different documents a knowledge entry's title then counted as fourteen times too long and lost to a short field value. Equal scores are ordered by document id, the same on every server.
60. **Results.** A hit gives its id, kind (`system`, `component`, `field`, `knowledgeEntry`, `attachment`), title (the record's name, a field's label or a list item's first short value, an entry's title, a file's name), its record (id, name, kind, system, parent component, class in the lookup's spelling, archived), where it matched (a field's key, label, section, type and item; an entry's id and number; a file's id, name and page or sheet with its name), a snippet, the reason (the first part with a match, in the order name, alias, short description, owner; a title before tags and text; or the exact term's: "Host name", "IP address", "KB number", "Thumbprint", "External ID"), whether an exact term matched, and a strength from 1 to 4 next to the best non-exact hit (exact ones are 4) for 4b's meter. A snippet is the best fragment of about 180 characters of the matching part, white space collapsed, every character escaped (`& < > " '`) and then each match wrapped in `<mark>`; the query's prefixes and typos are expanded once a request (each to at most 50 words, as the search used them), never against a hit's own text. A document keeps the first 50,000 characters of each text for showing (all of it is indexed): a match further on is found and its snippet shows the start. A hit without a fragment shows the start of its first part, escaped. Counts: each filter's values counted over the hits that pass every other filter (so a second value shows what it adds), read from the values each document carries for filtering; kinds, types, classes and environments list every value with 0 when none; templates every template not archived (and archived ones with hits), by name; owners those with hits, ignoring case as the filter does, under the first spelling met; archived as active and archived, counted whether archived hits are shown or not. Labels come from the lookups and templates when the search answers. An empty query has no hits and empty counts. `rebuilding` is true while this server's index is being rebuilt or can't be opened. Pages: 1 to 100 a page, at most the first 1,000 results (a 400 at `page` beyond); a filter takes at most 50 values of at most 200 characters; unknown kinds and template ids that aren't ids are 400s naming what to use.
61. **Quick results** (`GET search/quick?q=`) expand the query once and run it for each group: up to three systems and components, three knowledge entries and three attachments, archived records left out; and for a one-word query up to three field values whose host names or IP addresses start with it (the whole name first), each with the host it matched and the start marked. No counts, no paging.
62. **The endpoints.** `GET search` and `GET search/quick` need `CanRead`; `POST search/rebuild` needs `CanAdminister` (and the antiforgery token, as every POST), raises `Search:RebuildGeneration` (audited as a setting change) and answers 202 with the new generation; each server's indexer rebuilds within a poll or two. Searches have a rate limit of their own, counted apart from changes: `Api:Limits:SearchRequestsPerWindow`, 300 per person in each `Api:Limits:WindowSeconds` (60 seconds), so quick results asked as a person types never use up the changes they may make. Past it, a 429 with `Retry-After` and "Too many searches in a short time. Wait a moment and try again." Other reads stay unlimited. The OpenAPI document lists the `kind` filter's values.
63. **The performance test** builds an index of 500 systems (each with a long description, three components, a server, two runbook pages and ten knowledge entries: 11,000 documents, 5,000 entries) from a seeded made-up vocabulary, on disk, and times eleven typical queries 15 times each after a warm-up, alone in its own test collection: each query's median, for a search and for quick results, must be within 50 ms (a few milliseconds on the development machine, so the margin is wide), and the worst query a reader can send (sixteen long words, a page of 100) within a second. It is a test of the index (`Vitals.Search.Tests`) rather than of the API (spec 4 section 6 lists it under the API): building 500 systems through the database would take minutes, and the budget is the index's.
64. **An independent review** read the plans and their code while they were written, in three rounds, with a security lens on hostile files, the change feed's correctness, query injection and denial of service, snippet escaping and secret values. Found and fixed:
    - PDFs' LZW streams are sized before they are unpacked (a 770 KB PDF had allocated 3.4 GB), and Office text is read a chunk at a time (one 250 MB text node had allocated 1.5 GB); the unpack cap is lower, the pages before a cap are kept, and two files are read at a time.
    - The one-off pass claims each file first, gives the claim back when VITALS stops, and reads files left Busy.
    - Gaps are joined rather than dropped, keeping the younger one's time; gap reads are parameterised; trimming goes in batches and is checked after each read; the feed's highest number survives a trim of every row (which had made the indexer rebuild on every poll).
    - Highlighting expanded a prefix against a hit's own text without a cap (a four-letter word over a page of 3,000 similar words made a 500); the query is now expanded once a request, and a part the highlighter can't read is skipped. Whole 1 MB pages were read for every snippet (1.4 s and 4.2 GB a request for 100 such hits); a document now keeps 50,000 characters of each text for showing.
    - One unreadable record stopped all indexing; an index another process held stopped search until a restart; catching up read hundreds of systems at once; replaced documents made two servers rank differently (merged away hourly); owners were counted by spelling; components were left out of the type filter.
    - Tests that didn't prove what they said: the rate limit now shows a change still allowed after searches are used up; the rebuilding flag is cleared only by a poll that opened or rebuilt the index; the performance test checks each query; a real database refusal and a late commit across a restart are tested.
    - Accepted (recorded in the design log): SQL Server's out-of-order commits tested only by simulation on SQLite; rankings that differ slightly between merges; a deep match's snippet showing the page's start; an abandoned reader using the processor until it ends; locking between processes tested within one; the index files' permissions following the account's.

## Conventions for every task

- Continue on `feature/4a-search`, after plan 4a-1's tasks. This plan's last task fills in "Status at merge"; then the pull request.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"). Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Task 4) and the exit criteria do, after `npm ci` in `client/`.
- A test file that doesn't compile fails the whole build, so a task's "see them fail" step shows the first compile errors.
- Endpoint tests give each test a host of its own (`factory.With()`: its own database and index), so counts are its own, and catch the index up with `SearchIndexer.RunOnceAsync` instead of waiting.
- Playwright needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.
- **Counts at the start** (where plan 4a-1 ended): Search 44, Core 565, Data 707, Api 787, Export 191 tests; the client 665; Playwright 79.

## File map (created or changed in this plan)

```
src/Vitals.Search/Query/ (new)                                       the parser, the query, filters and counts, snippets, the request
src/Vitals.Search/Index/SearchIndex.Query.cs, SearchIndex.Quick.cs,  searching, quick results, BM25 as VITALS needs it
  VitalsSimilarity.cs (new); SearchIndex.cs, ISearchIndex.cs,
  IndexFields.cs (the id as a doc value, for ties)
src/Vitals.Api/Endpoints/SearchEndpoints.cs, Contracts/             the three endpoints and their shapes
  SearchContracts.cs, Search/SearchLabels.cs (new)
src/Vitals.Api/Http/RequestLimits.cs, OpenApiSetup.cs, Program.cs    the searches' rate limit; the kind filter's values; the endpoints
client/src/app/api/schema.d.ts                                      regenerated
Directory.Packages.props, src/Vitals.Search/Vitals.Search.csproj     the highlighter; internals for the API's tests
README.md, docs/design-log.md
tests/…                                                              the tests of each task
```

---

### Task 1: The query parser

Decision 58. `SearchQueryParser` takes a query apart into words, phrases and exclusions, refuses one longer than 200
characters (the endpoint answers that with a 400 first) and leaves out words past the sixteenth, counting them. Nothing
in a query is syntax.

**Files:**
- Create: `src/Vitals.Search/Query/SearchQueryParser.cs`
- Test: `tests/Vitals.Search.Tests/Query/SearchQueryParserTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Search.Tests/Query/SearchQueryParserTests.cs`:

~~~~csharp
using Vitals.Search.Query;

namespace Vitals.Search.Tests.Query;

/// <summary>Plain words, quoted phrases, "-word" exclusions, and nothing else (sub-project 4 spec 4a, "Query syntax", and 5).</summary>
public class SearchQueryParserTests
{
    [Fact]
    public void Plain_words_phrases_and_exclusions_are_taken_apart()
    {
        var query = SearchQueryParser.Parse("""  sftp  "connection timed out" -dev -"test server" timeout  """);

        Assert.Equal(["sftp", "timeout"], query.Words);
        Assert.Equal(["connection timed out"], query.Phrases);
        Assert.Equal(["dev", "test server"], query.Excluded);
        Assert.Equal(0, query.IgnoredWords);
    }

    [Theory]
    [InlineData("harbor* ?ayroll", new[] { "harbor*", "?ayroll" })]
    [InlineData("host:sqlclus01 AND (title:x OR y)", new[] { "host:sqlclus01", "AND", "(title:x", "OR", "y)" })]
    [InlineData("payrol~2 /pay.*/ +must ^boost \\escape", new[] { "payrol~2", "/pay.*/", "+must", "^boost", "\\escape" })]
    public void Lucene_syntax_means_nothing_and_stays_part_of_the_words(string typed, string[] words)
    {
        var query = SearchQueryParser.Parse(typed);

        Assert.Equal(words, query.Words);
        Assert.Empty(query.Phrases);
        Assert.Empty(query.Excluded);
    }

    [Fact]
    public void An_unclosed_quote_runs_to_the_end_and_a_lone_minus_or_empty_quotes_are_nothing()
    {
        var query = SearchQueryParser.Parse("""restart - "" "payroll export""");

        Assert.Equal(["restart"], query.Words);
        Assert.Equal(["payroll export"], query.Phrases);
        Assert.Empty(query.Excluded);
    }

    [Fact]
    public void Repeated_words_count_once_whatever_their_case()
    {
        Assert.Equal(["Harbor", "hr"], SearchQueryParser.Parse("Harbor harbor HARBOR hr").Words);
    }

    [Fact]
    public void Words_past_the_sixteenth_are_left_out_and_counted()
    {
        var query = SearchQueryParser.Parse(string.Join(' ', Enumerable.Range(1, 20).Select(i => $"w{i}")));

        Assert.Equal(16, query.Words.Count);
        Assert.Equal("w16", query.Words[^1]);
        Assert.Equal(4, query.IgnoredWords);
    }

    [Fact]
    public void Nothing_to_find_is_an_empty_query()
    {
        Assert.True(SearchQueryParser.Parse("   ").IsEmpty);
        Assert.True(SearchQueryParser.Parse(null).IsEmpty);
        Assert.True(SearchQueryParser.Parse("-dev -test").IsEmpty);
        Assert.False(SearchQueryParser.Parse("\"export fails\"").IsEmpty);
    }

    [Fact]
    public void A_query_longer_than_200_characters_is_refused()
    {
        Assert.Equal(200, SearchQueryParser.Parse(new string('a', 200)).Words[0].Length);
        Assert.Throws<ArgumentException>(() => SearchQueryParser.Parse(new string('a', 201)));
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0234: The type or namespace name 'Query' does not exist in the namespace 'Vitals.Search' (are you missing an assembly reference?) 
~~~~

- [ ] **Step 3: The parser**

Create `src/Vitals.Search/Query/SearchQueryParser.cs`:

~~~~csharp
using System.Text;

namespace Vitals.Search.Query;

/// <summary>
/// A query as typed, taken apart (sub-project 4 spec 4a, "Query syntax"): plain words, quoted phrases, and words or
/// phrases after a minus, which are left out. Nothing else in it means anything: there are no field prefixes,
/// operators, wildcards, fuzziness marks or regular expressions, and their characters are just characters of the words.
/// </summary>
/// <param name="Words">Plain words, as typed (each may also be an exact term: a host name, an address, a KB number, a thumbprint).</param>
/// <param name="Phrases">Quoted phrases, which a hit must contain.</param>
/// <param name="Excluded">Words and phrases after a minus, which a hit must not contain.</param>
/// <param name="IgnoredWords">How many words and phrases past <see cref="SearchQueryParser.MaxTerms"/> were left out.</param>
public sealed record ParsedQuery(IReadOnlyList<string> Words, IReadOnlyList<string> Phrases, IReadOnlyList<string> Excluded, int IgnoredWords)
{
    public static ParsedQuery Empty { get; } = new([], [], [], 0);

    /// <summary>True when nothing in it can find anything (only exclusions, or nothing at all).</summary>
    public bool IsEmpty => Words.Count == 0 && Phrases.Count == 0;
}

public static class SearchQueryParser
{
    /// <summary>The longest query (spec 5: "capped at 200 characters").</summary>
    public const int MaxLength = 200;

    /// <summary>The most words and phrases a query uses (spec 5: "limits on the number of terms"); the rest are left out.</summary>
    public const int MaxTerms = 16;

    /// <summary>Takes a query apart. A query longer than <see cref="MaxLength"/> must have been refused before.</summary>
    public static ParsedQuery Parse(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return ParsedQuery.Empty;
        }

        if (query.Length > MaxLength)
        {
            throw new ArgumentException($"A query may be at most {MaxLength} characters.", nameof(query));
        }

        var words = new List<string>();
        var phrases = new List<string>();
        var excluded = new List<string>();
        var ignored = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var i = 0;
        while (i < query.Length)
        {
            if (char.IsWhiteSpace(query[i]))
            {
                i++;
                continue;
            }

            var negated = query[i] == '-' && i + 1 < query.Length && !char.IsWhiteSpace(query[i + 1]);
            if (negated)
            {
                i++;
            }

            string term;
            bool quoted;
            if (query[i] == '"')
            {
                var end = query.IndexOf('"', i + 1);
                term = end < 0 ? query[(i + 1)..] : query[(i + 1)..end];
                i = end < 0 ? query.Length : end + 1;
                quoted = true;
            }
            else
            {
                var start = i;
                while (i < query.Length && !char.IsWhiteSpace(query[i]) && query[i] != '"')
                {
                    i++;
                }

                term = query[start..i];
                quoted = false;
            }

            term = Collapse(term);
            if (term.Length == 0 || (!quoted && term == "-") || !seen.Add((negated ? "-" : quoted ? "\"" : string.Empty) + term))
            {
                continue;
            }

            if (words.Count + phrases.Count + excluded.Count >= MaxTerms)
            {
                ignored++;
                continue;
            }

            (negated ? excluded : quoted ? phrases : words).Add(term);
        }

        return new ParsedQuery(words, phrases, excluded, ignored);
    }

    /// <summary>Trims and turns runs of white space into one space.</summary>
    private static string Collapse(string text)
    {
        var collapsed = new StringBuilder(text.Length);
        foreach (var c in text.Trim())
        {
            if (!char.IsWhiteSpace(c) || (collapsed.Length > 0 && collapsed[^1] != ' '))
            {
                collapsed.Append(char.IsWhiteSpace(c) ? ' ' : c);
            }
        }

        return collapsed.ToString();
    }
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    53, Skipped:     0, Total:    53
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   787, Skipped:     0, Total:   787
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Search/Query/SearchQueryParser.cs
git add tests/Vitals.Search.Tests/Query/SearchQueryParserTests.cs
git commit -q -F - <<'EOF'
feat(search): the query parser: words, quoted phrases and -exclusions; nothing else in a query means anything

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: Searching: ranking, filters and counts, paging, snippets and reasons

Decisions 59 and 60. The highlighter package; `QueryBuilder`, `FilterCollector`, `Snippets`, `SearchRequest` and the
results; `VitalsSimilarity`; `SearchIndex.Search`. A test estate in an index (Harbor HR with an alias, a server, a
certificate, its feed's knowledge entry and runbook; SQLCLUS01; Riverton ERP mentioning Harbor once; PeopleTrack,
archived) carries the guide's ranking cases and the rest.

**Files:**
- Create: `src/Vitals.Search/Index/SearchIndex.Query.cs`, `src/Vitals.Search/Index/VitalsSimilarity.cs`, `src/Vitals.Search/Query/FilterCollector.cs`, `src/Vitals.Search/Query/QueryBuilder.cs`, `src/Vitals.Search/Query/SearchRequest.cs`, `src/Vitals.Search/Query/Snippets.cs`
- Modify: `Directory.Packages.props`, `src/Vitals.Search/Index/ISearchIndex.cs`, `src/Vitals.Search/Index/IndexFields.cs`, `src/Vitals.Search/Index/SearchIndex.cs`, `src/Vitals.Search/Vitals.Search.csproj`
- Test: `tests/Vitals.Search.Tests/Query/RankingTests.cs`, `tests/Vitals.Search.Tests/Query/SearchTests.cs`, `tests/Vitals.Search.Tests/Support/Estate.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Search.Tests/Query/RankingTests.cs`:

~~~~csharp
using Vitals.Core.Search;
using Vitals.Search.Query;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Query;

/// <summary>
/// Ranking (sub-project 4 spec 4a and 6, the guide's cases): a name beats a long description, an alias counts as a
/// name, a knowledge entry's title ranks high, and an exact host, address, KB number or thumbprint ranks first; typos
/// and partial words are forgiven from 4 letters; phrases and exclusions work.
/// </summary>
public sealed class RankingTests : IDisposable
{
    private readonly Estate _estate = new();

    public void Dispose() => _estate.Dispose();

    private IReadOnlyList<SearchHit> Hits(string query) => _estate.Index.Search(new SearchRequest { Query = query }).Hits;

    [Fact]
    public void A_name_beats_a_long_description()
    {
        var hits = Hits("harbor");

        Assert.Equal(($"record:{_estate.Harbor.Id}", "Name"), (hits[0].Document.Id, hits[0].Reason));
        Assert.True(
            hits.ToList().FindIndex(h => h.Document.Id == $"record:{_estate.Harbor.Id}") < hits.ToList().FindIndex(h => h.Document.Record.Id == _estate.Erp.Id),
            "Harbor HR's name should rank above Riverton ERP's long description.");
    }

    [Fact]
    public void An_alias_finds_its_system_first()
    {
        var hit = Hits("HHR")[0];

        Assert.Equal(($"record:{_estate.Harbor.Id}", "Alias", "<mark>HHR</mark>"), (hit.Document.Id, hit.Reason, hit.Snippet));
    }

    [Fact]
    public void A_knowledge_entrys_title_ranks_high()
    {
        var hit = Hits("sftp timeout")[0];

        Assert.Equal((_estate.Kb31.Id, "KB title"), (hit.Document.Id, hit.Reason));
        Assert.Equal("Payroll export fails with <mark>SFTP</mark> <mark>timeout</mark>", hit.Snippet);
    }

    [Theory]
    [InlineData("sqlclus01-n1.riverton.example", "Host name")]
    [InlineData("SQLCLUS01-N1.riverton.example", "Host name")]
    [InlineData("10.20.30.41", "IP address")]
    public void An_exact_host_or_address_ranks_first(string query, string reason)
    {
        var hits = Hits(query);

        Assert.Equal((_estate.Server.Id, reason, true, 4), (hits[0].Document.Id, hits[0].Reason, hits[0].Exact, hits[0].Strength));
    }

    [Theory]
    [InlineData("KB-0031")]
    [InlineData("kb31")]
    [InlineData("kb-31")]
    public void A_knowledge_entrys_number_ranks_it_first(string query)
    {
        var hit = Hits(query)[0];

        Assert.Equal((_estate.Kb31.Id, "KB number", true), (hit.Document.Id, hit.Reason, hit.Exact));
    }

    [Fact]
    public void A_thumbprint_finds_its_certificate_first()
    {
        var hit = Hits(Estate.Thumbprint.Replace(":", string.Empty, StringComparison.Ordinal).ToLowerInvariant())[0];

        Assert.Equal((_estate.Certificate.Id, "Thumbprint"), (hit.Document.Id, hit.Reason));
    }

    [Fact]
    public void A_host_ranks_first_even_against_a_system_named_like_it()
    {
        var hits = Hits("sqlclus01-n1.riverton.example");

        Assert.Equal(_estate.Server.Id, hits[0].Document.Id);
        Assert.DoesNotContain(hits.Skip(1), h => h.Exact);
    }

    [Theory]
    [InlineData("payrol", "Payroll")]
    [InlineData("harbr", "Harbor")]
    [InlineData("timout", "timeout")]
    [InlineData("nrothwnid", "Northwind")]
    public void Typos_are_forgiven_one_edit_from_four_letters_and_two_from_eight(string query, string found)
    {
        Assert.Contains(Hits(query), h => h.Snippet.Contains($"<mark>{found}</mark>", StringComparison.Ordinal));
    }

    [Fact]
    public void Two_typos_in_a_word_under_eight_letters_or_any_in_one_under_four_are_not()
    {
        Assert.Empty(Hits("pyarlol"));
        Assert.Empty(Hits("hhx"));
    }

    [Fact]
    public void Partial_words_are_found_from_four_letters()
    {
        Assert.Equal($"record:{_estate.Harbor.Id}", Hits("harb")[0].Document.Id);
        Assert.Empty(Hits("har"));
    }

    [Fact]
    public void A_quoted_phrase_must_be_there_as_written()
    {
        Assert.Equal([_estate.Kb31.Id], Hits("\"export fails\"").Select(h => h.Document.Id));
        Assert.Empty(Hits("\"fails export\""));
    }

    [Fact]
    public void An_excluded_word_leaves_out_every_hit_that_has_it()
    {
        var hits = Hits("payroll -sftp");

        Assert.NotEmpty(hits);
        Assert.DoesNotContain(hits, h => h.Document.Parts.Any(p => p.Text.Contains("SFTP", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Of_three_words_or_more_a_hit_has_at_least_half()
    {
        Assert.Empty(Hits("harbor zebra quagga"));
        Assert.NotEmpty(Hits("harbor payroll quagga"));
        Assert.NotEmpty(Hits("harbor zebra"));
    }

    [Theory]
    [InlineData("*")]
    [InlineData("harb* OR pay~2 AND /pay.*/ (x) [a TO z] {b} +c -d ^e \\ title:payroll name:\"Harbor\"")]
    [InlineData("\"")]
    public void Query_syntax_is_never_run(string query)
    {
        var results = _estate.Index.Search(new SearchRequest { Query = query });

        Assert.DoesNotContain(results.Hits, h => h.Document.Record.IsArchived);
    }

    [Fact]
    public void Lucene_operators_are_words_like_any_other()
    {
        Assert.Equal(Hits("harbor").Select(h => h.Document.Id), Hits("harbor*").Select(h => h.Document.Id));
        Assert.Empty(Hits("title:payroll"));
    }
}
~~~~

Create `tests/Vitals.Search.Tests/Query/SearchTests.cs`:

~~~~csharp
using Vitals.Core.Search;
using Vitals.Search.Index;
using Vitals.Search.Query;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Query;

/// <summary>
/// The rest of a search (sub-project 4 spec 4a, 5 and 6): filters and their counts, archived records left out unless
/// asked for, paging, snippets that are escaped before matches are marked, reasons, and the rebuilding flag.
/// </summary>
public sealed class SearchTests : IDisposable
{
    private readonly Estate _estate = new();

    public void Dispose() => _estate.Dispose();

    private SearchResults Search(SearchRequest request) => _estate.Index.Search(request);

    [Fact]
    public void Each_filter_value_is_counted_with_every_other_filter_but_its_own()
    {
        var results = Search(new SearchRequest { Query = "payroll", Classes = ["B"] });

        Assert.Equal([_estate.Erp.Id], results.Hits.Select(h => h.Document.Record.Id).Distinct());
        Assert.Equal(results.Hits.Count, results.Total);
        Assert.Equal([("a", 4), ("b", 1)], results.Counts.Classes.Select(c => (c.Value, c.Count)));
        Assert.Equal([("developed", 1)], results.Counts.Types.Select(c => (c.Value, c.Count)));
        Assert.Equal([("dana whitfield", 1)], results.Counts.Owners.Select(c => (c.Value, c.Count)));
        Assert.Equal(
            [("system", 0), ("component", 0), ("field", 1), ("knowledgeEntry", 0), ("attachment", 0)],
            results.Counts.Kinds.Select(c => (c.Value, c.Count)));
        Assert.Equal((1, 0), (results.Counts.Active, results.Counts.Archived));
    }

    [Fact]
    public void Filters_take_any_of_their_values_and_all_of_them_together()
    {
        var results = Search(new SearchRequest
        {
            Query = "payroll",
            Kinds = [SearchHitKind.System, SearchHitKind.KnowledgeEntry],
            Owners = ["DANA WHITFIELD"],
            Environments = ["Production"],
            Templates = [Estate.VendedTemplate],
        });

        Assert.Equal([$"record:{_estate.Harbor.Id}", _estate.Kb31.Id], results.Hits.Select(h => h.Document.Id).Order(StringComparer.Ordinal).Reverse());
        Assert.Equal([("production", 2)], results.Counts.Environments.Select(c => (c.Value, c.Count)));
        Assert.Equal([_estate.Kb31.Id], Search(new SearchRequest { Query = "payroll", Types = ["Vended"], Kinds = [SearchHitKind.KnowledgeEntry] }).Hits.Select(h => h.Document.Id));
        Assert.Empty(Search(new SearchRequest { Query = "payroll", Types = ["Developed"], Kinds = [SearchHitKind.KnowledgeEntry] }).Hits);
    }

    [Fact]
    public void Archived_records_are_left_out_unless_asked_for_and_counted_either_way()
    {
        var active = Search(new SearchRequest { Query = "peopletrack" });
        var all = Search(new SearchRequest { Query = "peopletrack", IncludeArchived = true });

        Assert.Empty(active.Hits);
        Assert.Equal((0, 1), (active.Counts.Active, active.Counts.Archived));
        Assert.Equal([$"record:{_estate.PeopleTrack.Id}"], all.Hits.Select(h => h.Document.Id));
    }

    [Fact]
    public void Results_come_a_page_at_a_time_best_first_in_the_same_order_every_time()
    {
        var all = Search(new SearchRequest { Query = "payroll", PageSize = 100 });
        var second = Search(new SearchRequest { Query = "payroll", Page = 2, PageSize = 2 });

        Assert.Equal(all.Hits.Skip(2).Take(2).Select(h => h.Document.Id), second.Hits.Select(h => h.Document.Id));
        Assert.Equal(all.Total, second.Total);
        Assert.True(all.Hits.Zip(all.Hits.Skip(1)).All(pair => pair.First.Strength >= pair.Second.Strength));
        Assert.Equal(all.Hits.Select(h => h.Document.Id), Search(new SearchRequest { Query = "payroll", PageSize = 100 }).Hits.Select(h => h.Document.Id));
    }

    [Fact]
    public void A_snippet_is_escaped_before_its_matches_are_marked()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        index.Replace([harbor.SystemId], [Docs.Field(harbor, "notes", "Notes", "<script>alert('payroll')</script> & \"payroll\" <mark>", SearchPartKind.Long)]);
        index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));

        var hit = Assert.Single(index.Search(new SearchRequest { Query = "payroll" }).Hits);

        Assert.Equal("&lt;script&gt;alert(&#39;<mark>payroll</mark>&#39;)&lt;/script&gt; &amp; &quot;<mark>payroll</mark>&quot; &lt;mark&gt;", hit.Snippet);
        Assert.Equal("In Notes", hit.Reason);
    }

    [Fact]
    public void Owners_are_counted_ignoring_case_as_they_are_filtered()
    {
        var owners = Search(new SearchRequest { Query = "payroll" }).Counts.Owners;

        Assert.Equal(5, Assert.Single(owners).Count);
        Assert.Equal("dana whitfield", owners[0].Value.ToLowerInvariant());
    }

    [Fact]
    public void A_prefix_that_matches_thousands_of_words_in_a_hit_still_answers()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        index.Replace([harbor.SystemId], [Docs.Page(harbor, "users.csv", 1, string.Join(' ', Enumerable.Range(0, 3000).Select(i => $"user{i:D4}")))]);
        index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));

        var hit = Assert.Single(index.Search(new SearchRequest { Query = "user" }).Hits);

        Assert.Contains("<mark>user", hit.Snippet, StringComparison.Ordinal);
    }

    [Fact]
    public void A_hit_without_a_fragment_shows_the_start_of_its_text_escaped()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        index.Replace([harbor.SystemId], [Docs.Field(harbor, "servers", "Servers", "<b>Primary</b> & secondary", exact: ExactTerms.Ip("10.9.8.7"))]);
        index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));

        var hit = Assert.Single(index.Search(new SearchRequest { Query = "10.9.8.7" }).Hits);

        Assert.Equal(("IP address", "&lt;b&gt;Primary&lt;/b&gt; &amp; secondary"), (hit.Reason, hit.Snippet));
    }

    [Fact]
    public void A_match_deep_in_a_long_page_is_found_and_shows_the_start()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        var text = "Start of the runbook. " + string.Concat(Enumerable.Repeat("filler ", 10_000)) + "payroll";
        index.Replace([harbor.SystemId], [Docs.Page(harbor, "runbook.pdf", 3, text)]);
        index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));

        var hit = Assert.Single(index.Search(new SearchRequest { Query = "payroll" }).Hits);

        Assert.Equal("In runbook.pdf, page 3", hit.Reason);
        Assert.StartsWith("Start of the runbook. filler", hit.Snippet, StringComparison.Ordinal);
        Assert.Equal(IndexFields.StoredTextLimit, Assert.Single(index.Documents()).Parts[0].Text.Length);
    }

    [Fact]
    public void A_hit_says_where_it_matched()
    {
        var hits = Search(new SearchRequest { Query = "escalate northwind", PageSize = 100 }).Hits;

        Assert.Equal("In runbook.pdf, page 2", Assert.Single(hits, h => h.Document.Kind == SearchHitKind.Attachment).Reason);
        Assert.Equal("Short description", Search(new SearchRequest { Query = "county staff" }).Hits[0].Reason);
    }

    [Fact]
    public void A_snippet_is_a_short_window_around_the_match()
    {
        var hit = Search(new SearchRequest { Query = "mapping" }).Hits[0];

        Assert.Contains("<mark>mapping</mark>", hit.Snippet, StringComparison.Ordinal);
        Assert.True(hit.Snippet.Length < 220, hit.Snippet);
    }

    [Fact]
    public void A_search_during_a_rebuild_answers_from_what_there_is_and_says_so()
    {
        _estate.Index.Rebuilding = true;

        var results = Search(new SearchRequest { Query = "harbor" });

        Assert.True(results.Rebuilding);
        Assert.NotEmpty(results.Hits);
    }

    [Fact]
    public void Nothing_to_find_finds_nothing_and_words_left_out_are_counted()
    {
        Assert.Equal((0, false), (Search(new SearchRequest { Query = "  " }).Total, Search(new SearchRequest()).Rebuilding));
        Assert.Empty(Search(new SearchRequest { Query = "-harbor" }).Hits);
        Assert.Equal(4, Search(new SearchRequest { Query = string.Join(' ', Enumerable.Range(1, 20).Select(i => $"w{i}")) }).IgnoredWords);
    }

    [Fact]
    public void An_index_that_is_not_open_finds_nothing_and_says_it_is_being_rebuilt()
    {
        using var closed = new SearchIndex(Path.Combine(Path.GetTempPath(), $"vitals-search-test-{Guid.CreateVersion7():N}"));

        var results = closed.Search(new SearchRequest { Query = "harbor" });

        Assert.Equal((0, true), (results.Total, results.Rebuilding));
    }
}
~~~~

Create `tests/Vitals.Search.Tests/Support/Estate.cs`:

~~~~csharp
using Vitals.Core.Search;
using Vitals.Search.Index;

namespace Vitals.Search.Tests.Support;

/// <summary>
/// A small estate in an index, as the guide's search examples need it: Harbor HR (alias HHR) with its payroll export
/// feed, a knowledge entry, a server, a certificate and a runbook; SQLCLUS01; Riverton ERP, whose long description
/// mentions Harbor once; and PeopleTrack, archived.
/// </summary>
internal sealed class Estate : IDisposable
{
    public const string Thumbprint = "3A:7F:00:11:22:33:44:55:66:77:88:99:AA:BB:CC:DD:EE:FF:01:02";

    public static readonly Guid VendedTemplate = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    public static readonly Guid DevelopedTemplate = Guid.Parse("00000000-0000-0000-0000-0000000000a2");

    public Estate()
    {
        Harbor = Docs.System("Harbor HR", owner: "Dana Whitfield", environments: ["production"]);
        Feed = Docs.Component(Harbor, "Payroll export feed", owner: "Dana Whitfield", environments: ["production"]);
        Sql = Docs.System("SQLCLUS01", type: "infrastructure", classCode: "b", owner: "Lena Brooks", environments: ["production", "integration"], template: DevelopedTemplate);
        Erp = Docs.System("Riverton ERP", type: "developed", classCode: "b", owner: "dana whitfield", template: DevelopedTemplate);
        PeopleTrack = Docs.System("PeopleTrack", classCode: "c", archived: true);
        Kb31 = Docs.Knowledge(Feed, 31, "Payroll export fails with SFTP timeout", "Restore firewall rule RIV-HR-SFTP, then rerun the export.");
        Server = Docs.Field(
            Harbor,
            "environments",
            "Servers",
            "hrapp01.riverton.example",
            exact: [ExactTerms.Host("sqlclus01-n1.riverton.example"), ExactTerms.Ip("10.20.30.41")]) with
        {
            Parts =
            [
                new SearchPart(SearchPartKind.Short, "In Servers", "sqlclus01-n1.riverton.example"),
                new SearchPart(SearchPartKind.Short, "In Servers", "10.20.30.41"),
                new SearchPart(SearchPartKind.Short, "In Servers", "Database listener"),
            ],
        };
        Certificate = Docs.Field(Harbor, "certificates", "Certificates", "CN=hr.riverton.example", exact: ExactTerms.Thumbprint(Thumbprint)!);
        Documents =
        [
            Docs.Record(Harbor, aliases: ["HHR"], shortDescription: "Payroll and HR for county staff"),
            Docs.Field(Harbor, "longDescription", "Long description", "Harbor HR runs payroll for Riverton County. The harbor team owns it.", SearchPartKind.Long),
            Server,
            Certificate,
            Docs.Record(Feed),
            Docs.Field(Feed, "transferMethod", "Transfer method", "SFTP to sftp.northwind.example, 30 s timeout"),
            Kb31,
            Docs.Page(Feed, "runbook.pdf", 2, "Escalate the SFTP timeout to Northwind Bank after two failed retries."),
            Docs.Record(Sql),
            Docs.Record(Erp, shortDescription: "Finance and purchasing"),
            Docs.Field(Erp, "longDescription", "Long description", "Riverton ERP holds the general ledger. Payroll totals arrive from the HR system nightly; see the harbor interface notes in the vendor portal for the full field mapping and the retry schedule.", SearchPartKind.Long),
            Docs.Record(PeopleTrack, shortDescription: "Payroll before Harbor HR (retired)"),
        ];
        Index = SearchIndex.InMemory();
        Index.Replace([Harbor.SystemId, Sql.SystemId, Erp.SystemId, PeopleTrack.SystemId], Documents);
        Index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));
    }

    public SearchRecord Harbor { get; }

    public SearchRecord Feed { get; }

    public SearchRecord Sql { get; }

    public SearchRecord Erp { get; }

    public SearchRecord PeopleTrack { get; }

    public SearchDocument Kb31 { get; }

    public SearchDocument Server { get; }

    public SearchDocument Certificate { get; }

    public IReadOnlyList<SearchDocument> Documents { get; }

    public SearchIndex Index { get; }

    public void Dispose() => Index.Dispose();
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0246: The type or namespace name 'SearchHit' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'SearchRequest' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'SearchResults' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The query, the collector, the snippets and the search**

In `Directory.Packages.props`, replace:

~~~~xml
    <PackageVersion Include="HtmlSanitizer" Version="9.2.1039" />
    <PackageVersion Include="Lucene.Net" Version="4.8.0-beta00018" />
    <PackageVersion Include="Lucene.Net.Analysis.Common" Version="4.8.0-beta00018" />
    <PackageVersion Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.SpaProxy" Version="10.0.12" />
~~~~

with:

~~~~xml
    <PackageVersion Include="HtmlSanitizer" Version="9.2.1039" />
    <PackageVersion Include="Lucene.Net" Version="4.8.0-beta00018" />
    <PackageVersion Include="Lucene.Net.Analysis.Common" Version="4.8.0-beta00018" />
    <PackageVersion Include="Lucene.Net.Highlighter" Version="4.8.0-beta00018" />
    <PackageVersion Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.SpaProxy" Version="10.0.12" />
~~~~

In `src/Vitals.Search/Index/ISearchIndex.cs`, replace:

~~~~csharp

    /// <summary>Every document searches see, in no particular order.</summary>
    IReadOnlyList<SearchDocument> Documents();
}
~~~~

with:

~~~~csharp

    /// <summary>Every document searches see, in no particular order.</summary>
    IReadOnlyList<SearchDocument> Documents();

    /// <summary>A page of hits for a search, with its counts; see <see cref="SearchIndex.Search"/>.</summary>
    Query.SearchResults Search(Query.SearchRequest request);
}
~~~~

In `src/Vitals.Search/Index/IndexFields.cs`, replace:

~~~~csharp
/// How a <see cref="SearchDocument"/> is held in Lucene. Its text goes into five analyzed fields, one per weight, which
/// queries boost (a system's name or alias ×10, a component's ×5, a knowledge entry's title ×6, short values ×2, long
/// text ×1); its exact terms into a keyword field; what filters it into doc values (kind, type, class, template, owner,
/// environments, archived); and the whole document, as JSON, into one stored field, which results and snippets read.
/// </summary>
public static class IndexFields
{
~~~~

with:

~~~~csharp
/// How a <see cref="SearchDocument"/> is held in Lucene. Its text goes into five analyzed fields, one per weight, which
/// queries boost (a system's name or alias ×10, a component's ×5, a knowledge entry's title ×6, short values ×2, long
/// text ×1); its exact terms into a keyword field; what filters it into doc values (kind, type, class, template, owner,
/// environments, archived); and the whole document, as JSON, into one stored field, which results and snippets read
/// (long texts kept to their first <see cref="StoredTextLimit"/> characters there).
/// </summary>
public static class IndexFields
{
~~~~

In `src/Vitals.Search/Index/IndexFields.cs`, replace:

~~~~csharp
    public static IReadOnlyList<(string Field, float Boost)> Weighted { get; } =
        [(SystemName, 10f), (KnowledgeTitle, 6f), (ComponentName, 5f), (Short, 2f), (Long, 1f)];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string FieldOf(SearchPartKind kind) => kind switch
~~~~

with:

~~~~csharp
    public static IReadOnlyList<(string Field, float Boost)> Weighted { get; } =
        [(SystemName, 10f), (KnowledgeTitle, 6f), (ComponentName, 5f), (Short, 2f), (Long, 1f)];

    /// <summary>
    /// How much of a part's text a document keeps for showing (snippets): the first 50,000 characters. All of it is
    /// indexed, so a match further on is still found; the snippet then shows the start.
    /// </summary>
    public const int StoredTextLimit = 50_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string FieldOf(SearchPartKind kind) => kind switch
~~~~

In `src/Vitals.Search/Index/IndexFields.cs`, replace:

~~~~csharp
        var lucene = new Document
        {
            new StringField(Id, document.Id, Field.Store.YES),
            new StringField(System, record.SystemId.ToString(), Field.Store.NO),
            new StringField(Kind, KindName(document.Kind), Field.Store.NO),
            new SortedDocValuesField(Kind, new BytesRef(KindName(document.Kind))),
            new StringField(Archived, record.IsArchived ? "true" : "false", Field.Store.NO),
            new SortedDocValuesField(Archived, new BytesRef(record.IsArchived ? "true" : "false")),
            new SortedDocValuesField(Template, new BytesRef(record.TemplateId.ToString())),
            new StoredField(Stored, JsonSerializer.Serialize(document, Json)),
        };
        AddValue(lucene, Type, record.TypeCode);
        AddValue(lucene, Class, record.ClassCode);
~~~~

with:

~~~~csharp
        var lucene = new Document
        {
            new StringField(Id, document.Id, Field.Store.YES),
            new SortedDocValuesField(Id, new BytesRef(document.Id)),
            new StringField(System, record.SystemId.ToString(), Field.Store.NO),
            new StringField(Kind, KindName(document.Kind), Field.Store.NO),
            new SortedDocValuesField(Kind, new BytesRef(KindName(document.Kind))),
            new StringField(Archived, record.IsArchived ? "true" : "false", Field.Store.NO),
            new SortedDocValuesField(Archived, new BytesRef(record.IsArchived ? "true" : "false")),
            new SortedDocValuesField(Template, new BytesRef(record.TemplateId.ToString())),
            new StoredField(Stored, JsonSerializer.Serialize(Kept(document), Json)),
        };
        AddValue(lucene, Type, record.TypeCode);
        AddValue(lucene, Class, record.ClassCode);
~~~~

In `src/Vitals.Search/Index/IndexFields.cs`, replace:

~~~~csharp
        JsonSerializer.Deserialize<SearchDocument>(document.Get(Stored), Json)
        ?? throw new InvalidDataException($"The stored search document {document.Get(Id)} is empty.");

    private static void AddValue(Document document, string field, string? value)
    {
        if (!string.IsNullOrEmpty(value))
~~~~

with:

~~~~csharp
        JsonSerializer.Deserialize<SearchDocument>(document.Get(Stored), Json)
        ?? throw new InvalidDataException($"The stored search document {document.Get(Id)} is empty.");

    /// <summary>The document as it is kept for showing: each part's text cut to <see cref="StoredTextLimit"/> (never inside a surrogate pair).</summary>
    private static SearchDocument Kept(SearchDocument document) =>
        document.Parts.All(p => p.Text.Length <= StoredTextLimit)
            ? document
            : document with
            {
                Parts = [.. document.Parts.Select(p => p.Text.Length <= StoredTextLimit
                    ? p
                    : p with { Text = p.Text[..(char.IsHighSurrogate(p.Text[StoredTextLimit - 1]) ? StoredTextLimit - 1 : StoredTextLimit)] })],
            };

    private static void AddValue(Document document, string field, string? value)
    {
        if (!string.IsNullOrEmpty(value))
~~~~

In `src/Vitals.Search/Index/SearchIndex.cs`, replace:

~~~~csharp
using Lucene.Net.Index;
using Lucene.Net.Search;
using Lucene.Net.Search.Similarities;
using Lucene.Net.Store;
using Lucene.Net.Util;
using Vitals.Core.Search;
~~~~

with:

~~~~csharp
using Lucene.Net.Index;
using Lucene.Net.Search;
using Lucene.Net.Store;
using Lucene.Net.Util;
using Vitals.Core.Search;
~~~~

In `src/Vitals.Search/Index/SearchIndex.cs`, replace:

~~~~csharp

/// <summary>
/// The Lucene.NET index in a folder of its own on the server's disk (<c>Search:IndexPath</c>, the index itself in its
/// <c>lucene</c> folder, which is the only thing ever deleted). Scored with BM25. <see cref="Open"/> must be called
/// before anything else; until it succeeds the index is empty and searches say it is being rebuilt. Closing it drops
/// whatever wasn't committed: the indexer commits after each batch, with the state that batch reached.
/// </summary>
~~~~

with:

~~~~csharp

/// <summary>
/// The Lucene.NET index in a folder of its own on the server's disk (<c>Search:IndexPath</c>, the index itself in its
/// <c>lucene</c> folder, which is the only thing ever deleted). Scored with BM25 (<see cref="VitalsSimilarity"/>). <see cref="Open"/> must be called
/// before anything else; until it succeeds the index is empty and searches say it is being rebuilt. Closing it drops
/// whatever wasn't committed: the indexer commits after each batch, with the state that batch reached.
/// </summary>
~~~~

In `src/Vitals.Search/Index/SearchIndex.cs`, replace:

~~~~csharp
        var config = new IndexWriterConfig(LuceneVersion.LUCENE_48, VitalsAnalyzer.Instance)
        {
            OpenMode = OpenMode.CREATE_OR_APPEND,
            Similarity = new BM25Similarity(),
        };
        _writer = new IndexWriter(_open, config);
        State = IndexState.From(_writer.CommitData);
~~~~

with:

~~~~csharp
        var config = new IndexWriterConfig(LuceneVersion.LUCENE_48, VitalsAnalyzer.Instance)
        {
            OpenMode = OpenMode.CREATE_OR_APPEND,
            Similarity = VitalsSimilarity.Instance,
        };
        _writer = new IndexWriter(_open, config);
        State = IndexState.From(_writer.CommitData);
~~~~

In `src/Vitals.Search/Index/SearchIndex.cs`, replace:

~~~~csharp

    private sealed class Bm25Searchers : SearcherFactory
    {
        public override IndexSearcher NewSearcher(IndexReader reader) => new(reader) { Similarity = new BM25Similarity() };
    }
}
~~~~

with:

~~~~csharp

    private sealed class Bm25Searchers : SearcherFactory
    {
        public override IndexSearcher NewSearcher(IndexReader reader) => new(reader) { Similarity = VitalsSimilarity.Instance };
    }
}
~~~~

In `src/Vitals.Search/Vitals.Search.csproj`, replace:

~~~~xml
    <!-- The index (spec 1 section 9, sub-project 4 spec 2): Lucene.NET, Apache-2.0, in process. -->
    <PackageReference Include="Lucene.Net" />
    <PackageReference Include="Lucene.Net.Analysis.Common" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
~~~~

with:

~~~~xml
    <!-- The index (spec 1 section 9, sub-project 4 spec 2): Lucene.NET, Apache-2.0, in process. -->
    <PackageReference Include="Lucene.Net" />
    <PackageReference Include="Lucene.Net.Analysis.Common" />
    <PackageReference Include="Lucene.Net.Highlighter" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
~~~~

Create `src/Vitals.Search/Index/SearchIndex.Query.cs`:

~~~~csharp
using Lucene.Net.Search;
using Vitals.Search.Query;

namespace Vitals.Search.Index;

public sealed partial class SearchIndex
{
    /// <summary>Best match first; equal scores in the order of their ids, the same on every server.</summary>
    private static readonly Sort BestFirst = new(SortField.FIELD_SCORE, new SortField(IndexFields.Id, SortFieldType.STRING));

    /// <summary>
    /// Searches (sub-project 4 spec 4a): a page of hits, best first, each with its reason and snippet; the total; the
    /// counts per filter value; and whether the index is being rebuilt. A query with nothing to find (empty, or only
    /// exclusions) finds nothing.
    /// </summary>
    public SearchResults Search(SearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var parsed = SearchQueryParser.Parse(request.Query);
        var rebuilding = Rebuilding || !IsOpen;
        if (parsed.IsEmpty)
        {
            return new SearchResults([], 0, SearchCounts.Empty, rebuilding, parsed.IgnoredWords);
        }

        var (query, exact) = QueryBuilder.Build(parsed);
        return Read(
            searcher => Search(searcher, searcher.Rewrite(query), exact, request) with { Rebuilding = rebuilding, IgnoredWords = parsed.IgnoredWords },
            new SearchResults([], 0, SearchCounts.Empty, rebuilding, parsed.IgnoredWords));
    }

    /// <summary>
    /// One search with a query already expanded (<c>searcher.Rewrite</c>: its prefixes and typos turned into the terms
    /// they match, each to at most 50), which serves the search and the snippets alike, so the expansion, the costly
    /// part, is done once a request and never against a hit's own text.
    /// </summary>
    private static SearchResults Search(IndexSearcher searcher, Lucene.Net.Search.Query expanded, IReadOnlySet<string> exact, SearchRequest request)
    {
        var ranked = TopFieldCollector.Create(BestFirst, Math.Max(1, request.Page * request.PageSize), true, true, true, true);
        var collector = new FilterCollector(request, ranked);
        searcher.Search(expanded, collector);
        var page = ranked.GetTopDocs((request.Page - 1) * request.PageSize, request.PageSize);
        var best = float.IsNaN(page.MaxScore) ? 0 : page.MaxScore;
        var hits = page.ScoreDocs
            .Select(scored =>
            {
                var document = IndexFields.FromLucene(searcher.Doc(scored.Doc));
                var (reason, snippet, isExact) = Snippets.For(document, expanded, exact);
                return new SearchHit(document, reason, snippet, isExact, Strength(scored.Score, best, isExact));
            })
            .ToList();
        return new SearchResults(hits, collector.Total, collector.Counts(), false, 0);
    }

    /// <summary>4 for an exact match or one as good as the best; then 3, 2 and 1 by quarters of the best non-exact score.</summary>
    private static int Strength(float score, float best, bool exact)
    {
        if (exact)
        {
            return 4;
        }

        var bestText = best >= Query.QueryBuilder.ExactBoost ? best - Query.QueryBuilder.ExactBoost : best;
        return bestText <= 0 ? 1 : Math.Clamp((int)Math.Ceiling(4 * score / bestText), 1, 4);
    }
}
~~~~

Create `src/Vitals.Search/Index/VitalsSimilarity.cs`:

~~~~csharp
using Lucene.Net.Search;
using Lucene.Net.Search.Similarities;

namespace Vitals.Search.Index;

/// <summary>
/// BM25, with a field's average length taken over the documents that have the field. Lucene 4.8 divides by every
/// document in the index, and one index holds very different documents: only knowledge entries have titles, only
/// systems have system names. A knowledge entry's six-word title then looked fourteen times longer than average and
/// scored as if buried in text, so a title match lost to a short field value despite its boost.
/// </summary>
public sealed class VitalsSimilarity : BM25Similarity
{
    public static VitalsSimilarity Instance { get; } = new();

    protected override float AvgFieldLength(CollectionStatistics collectionStats)
    {
        ArgumentNullException.ThrowIfNull(collectionStats);
        return collectionStats.SumTotalTermFreq <= 0 || collectionStats.DocCount <= 0
            ? 1f
            : (float)(collectionStats.SumTotalTermFreq / (double)collectionStats.DocCount);
    }
}
~~~~

Create `src/Vitals.Search/Query/FilterCollector.cs`:

~~~~csharp
using Lucene.Net.Index;
using Lucene.Net.Search;
using Lucene.Net.Util;
using Vitals.Core.Search;
using Vitals.Search.Index;

namespace Vitals.Search.Query;

/// <summary>
/// Collects a search's hits through its filters and counts every filter's values as it goes, from doc values (no
/// stored field is read): a hit that passes every filter goes to the ranked collector and the total; each dimension's
/// values are counted over the hits that pass every other filter (spec 4a, "counts per filter value"). Archived hits
/// are a filter of their own, so they are counted even when they aren't shown.
/// </summary>
internal sealed class FilterCollector : ICollector
{
    private const int KindDimension = 0;
    private const int EnvironmentDimension = 5;
    private const int ArchivedDimension = 6;

    private static readonly string[] Fields =
        [IndexFields.Kind, IndexFields.Type, IndexFields.Class, IndexFields.Template, IndexFields.Owner, IndexFields.Environment, IndexFields.Archived];

    private readonly ICollector _ranked;
    private readonly HashSet<string>?[] _wanted;
    // Owners are counted ignoring case, as they are filtered, under the first spelling met.
    private readonly Dictionary<string, int>[] _counts = [.. Fields.Select(f => new Dictionary<string, int>(f == IndexFields.Owner ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal))];
    private readonly SortedDocValues?[] _values = new SortedDocValues?[Fields.Length];
    private readonly bool[]?[] _accepted = new bool[]?[Fields.Length];
    private readonly int[][] _ordCounts = new int[Fields.Length][];
    private SortedSetDocValues? _environments;

    public FilterCollector(SearchRequest request, ICollector ranked)
    {
        _ranked = ranked;
        _wanted =
        [
            Wanted(request.Kinds.Select(IndexFields.KindName), StringComparer.Ordinal),
            Wanted(request.Types.Select(t => t.Trim().ToLowerInvariant()), StringComparer.Ordinal),
            Wanted(request.Classes.Select(c => c.Trim().ToLowerInvariant()), StringComparer.Ordinal),
            Wanted(request.Templates.Select(t => t.ToString()), StringComparer.Ordinal),
            Wanted(request.Owners.Select(o => o.Trim()), StringComparer.OrdinalIgnoreCase),
            Wanted(request.Environments.Select(e => e.Trim().ToLowerInvariant()), StringComparer.Ordinal),
            request.IncludeArchived ? null : new HashSet<string>(["false"], StringComparer.Ordinal),
        ];
    }

    /// <summary>Hits that passed every filter.</summary>
    public int Total { get; private set; }

    public bool AcceptsDocsOutOfOrder => _ranked.AcceptsDocsOutOfOrder;

    public void SetScorer(Scorer scorer) => _ranked.SetScorer(scorer);

    public void SetNextReader(AtomicReaderContext context)
    {
        Fold();
        var reader = context.AtomicReader;
        for (var d = 0; d < Fields.Length; d++)
        {
            if (d == EnvironmentDimension)
            {
                _environments = reader.GetSortedSetDocValues(Fields[d]);
                var count = (int)(_environments?.ValueCount ?? 0);
                _ordCounts[d] = new int[count];
                _accepted[d] = Accepted(d, count, ord =>
                {
                    var term = new BytesRef();
                    _environments!.LookupOrd(ord, term);
                    return term.Utf8ToString();
                });
                continue;
            }

            var values = _values[d] = reader.GetSortedDocValues(Fields[d]);
            var valueCount = values?.ValueCount ?? 0;
            _ordCounts[d] = new int[valueCount];
            _accepted[d] = Accepted(d, valueCount, ord =>
            {
                var term = new BytesRef();
                values!.LookupOrd((int)ord, term);
                return term.Utf8ToString();
            });
        }

        _ranked.SetNextReader(context);
    }

    public void Collect(int doc)
    {
        Span<int> ords = stackalloc int[Fields.Length];
        Span<bool> pass = stackalloc bool[Fields.Length];
        var failures = 0;
        for (var d = 0; d < Fields.Length; d++)
        {
            if (d == EnvironmentDimension)
            {
                pass[d] = _wanted[d] is null || EnvironmentAccepted(doc);
            }
            else
            {
                ords[d] = _values[d]?.GetOrd(doc) ?? -1;
                pass[d] = _wanted[d] is null || (ords[d] >= 0 && _accepted[d]![ords[d]]);
            }

            if (!pass[d])
            {
                failures++;
            }
        }

        if (failures == 0)
        {
            Total++;
            _ranked.Collect(doc);
        }

        if (failures > 1)
        {
            return;
        }

        for (var d = 0; d < Fields.Length; d++)
        {
            if (failures == 1 && pass[d])
            {
                continue;
            }

            if (d == EnvironmentDimension)
            {
                if (_environments is { } environments)
                {
                    environments.SetDocument(doc);
                    for (var ord = environments.NextOrd(); ord != SortedSetDocValues.NO_MORE_ORDS; ord = environments.NextOrd())
                    {
                        _ordCounts[d][ord]++;
                    }
                }
            }
            else if (ords[d] >= 0)
            {
                _ordCounts[d][ords[d]]++;
            }
        }
    }

    /// <summary>The counts, once every segment has been collected.</summary>
    public SearchCounts Counts()
    {
        Fold();
        var kinds = Enum.GetValues<SearchHitKind>()
            .Select(k => new SearchCount(IndexFields.KindName(k), _counts[KindDimension].GetValueOrDefault(IndexFields.KindName(k))))
            .ToList();
        return new SearchCounts(
            kinds,
            Ordered(1),
            Ordered(2),
            Ordered(3),
            Ordered(4),
            Ordered(EnvironmentDimension),
            _counts[ArchivedDimension].GetValueOrDefault("false"),
            _counts[ArchivedDimension].GetValueOrDefault("true"));
    }

    private bool EnvironmentAccepted(int doc)
    {
        if (_environments is not { } environments)
        {
            return false;
        }

        environments.SetDocument(doc);
        for (var ord = environments.NextOrd(); ord != SortedSetDocValues.NO_MORE_ORDS; ord = environments.NextOrd())
        {
            if (_accepted[EnvironmentDimension]![ord])
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>For a filtered dimension, which of this segment's values it accepts.</summary>
    private bool[]? Accepted(int dimension, long valueCount, Func<long, string> valueOf)
    {
        if (_wanted[dimension] is not { } wanted)
        {
            return null;
        }

        var accepted = new bool[valueCount];
        for (long ord = 0; ord < valueCount; ord++)
        {
            accepted[ord] = wanted.Contains(valueOf(ord));
        }

        return accepted;
    }

    /// <summary>Adds the segment's counts to the totals by value.</summary>
    private void Fold()
    {
        for (var d = 0; d < Fields.Length; d++)
        {
            if (_ordCounts[d] is not { } counts)
            {
                continue;
            }

            for (var ord = 0; ord < counts.Length; ord++)
            {
                if (counts[ord] == 0)
                {
                    continue;
                }

                var term = new BytesRef();
                if (d == EnvironmentDimension)
                {
                    _environments!.LookupOrd(ord, term);
                }
                else
                {
                    _values[d]!.LookupOrd(ord, term);
                }

                var value = term.Utf8ToString();
                _counts[d][value] = _counts[d].GetValueOrDefault(value) + counts[ord];
            }

            _ordCounts[d] = [];
        }
    }

    private List<SearchCount> Ordered(int dimension) =>
        [.. _counts[dimension].OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.OrdinalIgnoreCase).Select(c => new SearchCount(c.Key, c.Value))];

    private static HashSet<string>? Wanted(IEnumerable<string> values, StringComparer comparer)
    {
        var set = new HashSet<string>(values.Where(v => v.Length > 0), comparer);
        return set.Count == 0 ? null : set;
    }
}
~~~~

Create `src/Vitals.Search/Query/QueryBuilder.cs`:

~~~~csharp
using Lucene.Net.Index;
using Lucene.Net.Search;
using Vitals.Core.Search;
using Vitals.Search.Index;

namespace Vitals.Search.Query;

/// <summary>
/// Builds the Lucene query from a parsed one (sub-project 4 spec 4a, "Ranking"), from the analyzed words only, so no
/// query syntax ever reaches Lucene. For each plain word: its exact terms (a host name, an address, a KB number, a
/// thumbprint, an external id), each worth <see cref="ExactBoost"/> so an exact match ranks first; and the word in
/// each of the five text fields with its boost, plus, for words of 4 letters or more, as a prefix and with typos
/// forgiven (one edit, two from 8 letters), each expanding to at most <see cref="MaxExpansions"/> terms. A word that
/// is several words to the analyzer (<c>sqlclus01-n1</c>) is a phrase. A hit must match one or two of the words, or
/// at least half of three or more; every quoted phrase; and none of the exclusions.
/// </summary>
internal static class QueryBuilder
{
    public const float ExactBoost = 10_000f;
    public const int MaxExpansions = 50;
    public const int PartialFrom = 4;
    public const int TwoEditsFrom = 8;

    private const float PrefixWeight = 0.5f;
    private const float FuzzyWeight = 0.4f;

    /// <summary>The query, and the exact terms it looks for (to tell which hits matched one).</summary>
    public static (Lucene.Net.Search.Query Query, IReadOnlySet<string> Exact) Build(ParsedQuery parsed)
    {
        var root = new BooleanQuery();
        var exact = new HashSet<string>(StringComparer.Ordinal);
        foreach (var word in parsed.Words)
        {
            var clause = new BooleanQuery();
            foreach (var term in ExactTerms.Of(word))
            {
                exact.Add(term.Term);
                clause.Add(new ConstantScoreQuery(new TermQuery(new Term(IndexFields.Exact, term.Term))) { Boost = ExactBoost }, Occur.SHOULD);
            }

            AddText(clause, VitalsAnalyzer.Words(word), partial: true);
            root.Add(clause, Occur.SHOULD);
        }

        var words = root.Clauses.Count;
        if (words > 0)
        {
            root.MinimumNumberShouldMatch = words <= 2 ? 1 : (words + 1) / 2;
        }

        foreach (var phrase in parsed.Phrases)
        {
            var clause = new BooleanQuery();
            AddText(clause, VitalsAnalyzer.Words(phrase), partial: false);
            root.Add(clause, Occur.MUST);
        }

        foreach (var excluded in parsed.Excluded)
        {
            var clause = new BooleanQuery();
            foreach (var term in ExactTerms.Of(excluded))
            {
                clause.Add(new TermQuery(new Term(IndexFields.Exact, term.Term)), Occur.SHOULD);
            }

            AddText(clause, VitalsAnalyzer.Words(excluded), partial: false);
            root.Add(clause, Occur.MUST_NOT);
        }

        return (root, exact);
    }

    private static void AddText(BooleanQuery clause, List<string> words, bool partial)
    {
        if (words.Count == 0)
        {
            return;
        }

        foreach (var (field, boost) in IndexFields.Weighted)
        {
            if (words.Count > 1)
            {
                var phrase = new PhraseQuery { Boost = boost };
                foreach (var word in words)
                {
                    phrase.Add(new Term(field, word));
                }

                clause.Add(phrase, Occur.SHOULD);
                continue;
            }

            var term = new Term(field, words[0]);
            clause.Add(new TermQuery(term) { Boost = boost }, Occur.SHOULD);
            if (partial && words[0].Length >= PartialFrom)
            {
                clause.Add(new PrefixQuery(term) { Boost = boost * PrefixWeight, MultiTermRewriteMethod = new MultiTermQuery.TopTermsScoringBooleanQueryRewrite(MaxExpansions) }, Occur.SHOULD);
                clause.Add(new FuzzyQuery(term, words[0].Length >= TwoEditsFrom ? 2 : 1, 1, MaxExpansions, true) { Boost = boost * FuzzyWeight }, Occur.SHOULD);
            }
        }
    }
}
~~~~

Create `src/Vitals.Search/Query/SearchRequest.cs`:

~~~~csharp
using Vitals.Core.Search;

namespace Vitals.Search.Query;

/// <summary>
/// A search (sub-project 4 spec 4a, "Search API"): the query, the filters (any of a filter's values; every filter
/// given), whether archived records count, and the page. Archived records are left out unless asked for.
/// </summary>
public sealed record SearchRequest
{
    public const int MaxPageSize = 100;

    /// <summary>How deep results can be paged.</summary>
    public const int MaxResults = 1000;

    public string? Query { get; init; }

    public IReadOnlyCollection<SearchHitKind> Kinds { get; init; } = [];

    /// <summary>System type codes, any case.</summary>
    public IReadOnlyCollection<string> Types { get; init; } = [];

    /// <summary>System class codes, any case; a component has its system's class.</summary>
    public IReadOnlyCollection<string> Classes { get; init; } = [];

    public IReadOnlyCollection<Guid> Templates { get; init; } = [];

    /// <summary>Owners' names, any case.</summary>
    public IReadOnlyCollection<string> Owners { get; init; } = [];

    /// <summary>Environment codes, any case.</summary>
    public IReadOnlyCollection<string> Environments { get; init; } = [];

    public bool IncludeArchived { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

/// <summary>
/// One hit: the document, the reason it ranked ("Alias", "Host name", "KB title", "In Servers", "In runbook.pdf, page
/// 3"), a snippet of HTML-escaped text with the matches in <c>&lt;mark&gt;</c>, whether an exact term matched, and how
/// strong the match is next to the best one, from 1 to 4.
/// </summary>
public sealed record SearchHit(SearchDocument Document, string Reason, string Snippet, bool Exact, int Strength);

/// <summary>How many hits have a filter's value.</summary>
public sealed record SearchCount(string Value, int Count);

/// <summary>
/// The hits for each value of each filter (spec 4a: "counts per filter value"): each counted with the query and every
/// other filter applied, but not its own, so choosing a second value shows what it would add. Archived hits are
/// counted whether or not they are shown.
/// </summary>
public sealed record SearchCounts(
    IReadOnlyList<SearchCount> Kinds,
    IReadOnlyList<SearchCount> Types,
    IReadOnlyList<SearchCount> Classes,
    IReadOnlyList<SearchCount> Templates,
    IReadOnlyList<SearchCount> Owners,
    IReadOnlyList<SearchCount> Environments,
    int Active,
    int Archived)
{
    public static SearchCounts Empty { get; } = new([], [], [], [], [], [], 0, 0);
}

/// <summary>A page of hits, the total, the counts, and whether the index was being rebuilt (so the results may be incomplete).</summary>
public sealed record SearchResults(IReadOnlyList<SearchHit> Hits, int Total, SearchCounts Counts, bool Rebuilding, int IgnoredWords);
~~~~

Create `src/Vitals.Search/Query/Snippets.cs`:

~~~~csharp
using System.Text;
using Lucene.Net.Search;
using Lucene.Net.Search.Highlight;
using Vitals.Core.Search;
using Vitals.Search.Index;

namespace Vitals.Search.Query;

/// <summary>
/// A hit's snippet and the reason it ranked (sub-project 4 spec 4a and 5). The document's parts are tried in their
/// order (a name before an alias, a title before the text); the first with a match gives the reason ("Alias", "In
/// Servers") and the snippet: its best fragment of about <see cref="Length"/> characters, every character of the text
/// HTML-escaped and only then each match wrapped in <c>&lt;mark&gt;</c>, so no stored text ever becomes markup. An
/// exact term that matched gives its own reason ("Host name"). A hit with no fragment (or a match past the first
/// <see cref="IndexFields.StoredTextLimit"/> characters of a long part, which is all a document keeps for showing)
/// shows the start of its first part, escaped.
/// </summary>
internal static class Snippets
{
    public const int Length = 180;

    private static readonly SimpleHTMLFormatter Marks = new("<mark>", "</mark>");

    /// <summary>
    /// The reason and snippet of one hit. <paramref name="query"/> must be the search's query rewritten (its prefixes and
    /// typos expanded to the terms it matched), so highlighting never expands them again against the hit's own text,
    /// which has no cap on how many terms a prefix finds. A part the highlighter can't read is skipped.
    /// </summary>
    public static (string Reason, string Snippet, bool Exact) For(SearchDocument document, Lucene.Net.Search.Query query, IReadOnlySet<string> exactTerms)
    {
        var exact = document.Exact.FirstOrDefault(t => exactTerms.Contains(t.Term));
        foreach (var part in document.Parts)
        {
            var field = IndexFields.FieldOf(part.Kind);
            var scorer = new QueryScorer(query, field) { ExpandMultiTermQuery = false };
            var highlighter = new Highlighter(Marks, HtmlEscape.Instance, scorer)
            {
                TextFragmenter = new SimpleSpanFragmenter(scorer, Length),
                MaxDocCharsToAnalyze = IndexFields.StoredTextLimit,
            };
            string? fragment;
            try
            {
                fragment = highlighter.GetBestFragment(VitalsAnalyzer.Instance, field, Collapse(part.Text));
            }
            catch (Exception ex) when (ex is BooleanQuery.TooManyClausesException or InvalidTokenOffsetsException or InvalidOperationException)
            {
                fragment = null;
            }

            if (fragment is { Length: > 0 })
            {
                return (exact?.Reason ?? part.Reason, fragment.Trim(), exact is not null);
            }
        }

        var first = document.Parts.FirstOrDefault();
        var start = first is null ? string.Empty : Collapse(first.Text);
        return (exact?.Reason ?? first?.Reason ?? string.Empty, HtmlEscape.Instance.EncodeText(start.Length > Length ? start[..Length] : start), exact is not null);
    }

    /// <summary>White space of any kind and length, a single space.</summary>
    private static string Collapse(string text)
    {
        var collapsed = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (!char.IsWhiteSpace(c))
            {
                collapsed.Append(c);
            }
            else if (collapsed.Length > 0 && collapsed[^1] != ' ')
            {
                collapsed.Append(' ');
            }
        }

        return collapsed.ToString().TrimEnd();
    }

    /// <summary>Escapes the five characters that matter in HTML text and attributes, and nothing else.</summary>
    internal sealed class HtmlEscape : IEncoder
    {
        public static HtmlEscape Instance { get; } = new();

        public string EncodeText(string originalText)
        {
            var escaped = new StringBuilder(originalText.Length);
            foreach (var c in originalText)
            {
                escaped.Append(c switch
                {
                    '&' => "&amp;",
                    '<' => "&lt;",
                    '>' => "&gt;",
                    '"' => "&quot;",
                    '\'' => "&#39;",
                    _ => c.ToString(),
                });
            }

            return escaped.ToString();
        }
    }
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    91, Skipped:     0, Total:    91
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   787, Skipped:     0, Total:   787
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add Directory.Packages.props src/Vitals.Search/Index/ISearchIndex.cs src/Vitals.Search/Index/IndexFields.cs src/Vitals.Search/Index/SearchIndex.Query.cs src/Vitals.Search/Index/SearchIndex.cs src/Vitals.Search/Index/VitalsSimilarity.cs src/Vitals.Search/Query/FilterCollector.cs src/Vitals.Search/Query/QueryBuilder.cs src/Vitals.Search/Query/SearchRequest.cs src/Vitals.Search/Query/Snippets.cs src/Vitals.Search/Vitals.Search.csproj
git add tests/Vitals.Search.Tests/Query/RankingTests.cs tests/Vitals.Search.Tests/Query/SearchTests.cs tests/Vitals.Search.Tests/Support/Estate.cs
git commit -q -F - <<'EOF'
feat(search): searching: boosts, exact terms first, typos and partial words, phrases and exclusions, filters with counts, paging, escaped snippets and reasons

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: Quick results, and the 50 ms budget

Decisions 61 and 63. `SearchIndex.Quick` and the performance test, timed alone in a collection of its own.

**Files:**
- Create: `src/Vitals.Search/Index/SearchIndex.Quick.cs`
- Modify: `src/Vitals.Search/Index/ISearchIndex.cs`, `src/Vitals.Search/Query/SearchRequest.cs`
- Test: `tests/Vitals.Search.Tests/Query/PerformanceTests.cs`, `tests/Vitals.Search.Tests/Query/QuickTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Search.Tests/Query/PerformanceTests.cs`:

~~~~csharp
using System.Diagnostics;
using Vitals.Core.Search;
using Vitals.Search.Index;
using Vitals.Search.Query;
using Vitals.Search.Tests.Support;
using Xunit.Abstractions;

namespace Vitals.Search.Tests.Query;

/// <summary>Timed alone, so other tests don't share the processor.</summary>
[CollectionDefinition(nameof(PerformanceTests), DisableParallelization = true)]
public sealed class PerformanceCollection;

/// <summary>
/// The budget (sub-project 4 spec 4, "Performance"): a typical query over 500 systems, 5,000 knowledge entries and
/// their attachments answers within 50 ms. The estate is made up (words drawn from a fixed vocabulary, seeded, so every
/// run is the same) and indexed on disk as on a server. Each of eleven typical queries is warmed up once, then timed
/// 15 times; each one's median must be within the budget, for a search and for quick results. On the development
/// machine they are a few milliseconds. The worst query a reader can send (sixteen long words, a page of 100) must
/// still answer within a second.
/// </summary>
[Collection(nameof(PerformanceTests))]
public sealed class PerformanceTests(ITestOutputHelper output) : IDisposable
{
    private const int Systems = 500;
    private const int EntriesPerSystem = 10;
    private const double BudgetMilliseconds = 50;

    private static readonly string[] Queries =
    [
        "payroll export", "harbor", "sftp timeout", "KB-1234", "10.20.30.41", "certificate renewal", "restart the service",
        "hrapp0042", "timout", "\"connection reset\"", "databse -archive",
    ];

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"vitals-search-perf-{Guid.CreateVersion7():N}");

    public void Dispose()
    {
        if (Directory.Exists(_path))
        {
            Directory.Delete(_path, recursive: true);
        }
    }

    [Fact]
    public void A_typical_search_and_quick_results_answer_within_50_milliseconds()
    {
        using var index = new SearchIndex(_path);
        index.Open();
        var built = Stopwatch.StartNew();
        var random = new Random(4031);
        var words = Vocabulary(random);
        var number = 0;
        for (var s = 0; s < Systems; s++)
        {
            var system = Docs.System($"System {s:D3} {Pick(words, random)}", classCode: "abcd"[s % 4].ToString(), owner: $"Owner {s % 40}", environments: ["production"]);
            var documents = new List<SearchDocument>
            {
                Docs.Record(system, aliases: [$"S{s:D3}"], shortDescription: Text(words, random, 12)),
                Docs.Field(system, "longDescription", "Long description", Text(words, random, 120), SearchPartKind.Long),
                Docs.Field(system, "vendor", "Vendor", Text(words, random, 3)),
                Docs.Field(system, "servers", "Servers", $"hrapp{s:D4}.riverton.example", exact: [ExactTerms.Host($"hrapp{s:D4}.riverton.example"), ExactTerms.Ip($"10.20.{s / 250}.{s % 250}")]),
                Docs.Page(system, $"runbook-{s:D3}.pdf", 1, Text(words, random, 300)),
                Docs.Page(system, $"runbook-{s:D3}.pdf", 2, Text(words, random, 300)),
            };
            for (var c = 0; c < 3; c++)
            {
                var component = Docs.Component(system, $"Component {c} of {s:D3} {Pick(words, random)}");
                documents.Add(Docs.Record(component));
                documents.Add(Docs.Field(component, "schedule", "Schedule", Text(words, random, 8)));
            }

            for (var k = 0; k < EntriesPerSystem; k++)
            {
                documents.Add(Docs.Knowledge(system, ++number, Text(words, random, 7), Text(words, random, 60)));
            }

            index.Replace([system.SystemId], documents);
        }

        index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));
        output.WriteLine($"Indexed {index.Count} documents in {built.ElapsedMilliseconds} ms.");

        var searches = Time(query => index.Search(new SearchRequest { Query = query }));
        var quick = Time(query => index.Quick(query));

        foreach (var (query, timings) in searches)
        {
            output.WriteLine($"{query}: median {Median(timings):0.0} ms; quick results {Median(quick[query]):0.0} ms.");
        }

        Assert.All(searches, pair => Assert.True(Median(pair.Value) <= BudgetMilliseconds, $"{pair.Key}: a typical search took {Median(pair.Value):0.0} ms."));
        Assert.All(quick, pair => Assert.True(Median(pair.Value) <= BudgetMilliseconds, $"{pair.Key}: typical quick results took {Median(pair.Value):0.0} ms."));
        Assert.NotEmpty(index.Search(new SearchRequest { Query = "KB-1234" }).Hits);

        // The worst a reader can ask: sixteen long made-up words, each with its typos and prefixes, a page of 100.
        var worst = string.Join(' ', Enumerable.Range(0, 16).Select(_ => Pick(words, random) + "ing"));
        var watch = Stopwatch.StartNew();
        index.Search(new SearchRequest { Query = worst, PageSize = 100 });
        output.WriteLine($"The worst query took {watch.ElapsedMilliseconds} ms.");
        Assert.True(watch.ElapsedMilliseconds < 1000, $"The worst query took {watch.ElapsedMilliseconds} ms.");
    }

    /// <summary>Each query's timings: warmed up once, then timed 15 times.</summary>
    private static Dictionary<string, List<double>> Time(Func<string, object> run)
    {
        var timings = new Dictionary<string, List<double>>();
        foreach (var query in Queries)
        {
            run(query);
            timings[query] = [];
            for (var i = 0; i < 15; i++)
            {
                var watch = Stopwatch.StartNew();
                run(query);
                timings[query].Add(watch.Elapsed.TotalMilliseconds);
            }
        }

        return timings;
    }

    private static double Median(List<double> timings) => timings.Order().ElementAt(timings.Count / 2);

    private static string[] Vocabulary(Random random)
    {
        string[] common = ["payroll", "export", "harbor", "sftp", "timeout", "certificate", "renewal", "restart", "service", "connection", "reset", "database", "archive", "riverton", "northwind", "firewall", "rule", "backup", "restore", "login"];
        const string letters = "abcdefghijklmnopqrstuvwxyz";
        return [.. common, .. Enumerable.Range(0, 3000).Select(_ => new string([.. Enumerable.Range(0, random.Next(3, 11)).Select(_ => letters[random.Next(letters.Length)])]))];
    }

    private static string Pick(string[] words, Random random) => words[random.Next(words.Length)];

    private static string Text(string[] words, Random random, int count) => string.Join(' ', Enumerable.Range(0, count).Select(_ => Pick(words, random)));
}
~~~~

Create `tests/Vitals.Search.Tests/Query/QuickTests.cs`:

~~~~csharp
using Vitals.Core.Search;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Query;

/// <summary>The top bar's quick results (sub-project 4 spec 4a, <c>GET search/quick</c>): a few of each group, hosts by their start.</summary>
public sealed class QuickTests : IDisposable
{
    private readonly Estate _estate = new();

    public void Dispose() => _estate.Dispose();

    [Fact]
    public void A_query_finds_a_few_records_knowledge_entries_and_attachments()
    {
        var quick = _estate.Index.Quick("payroll");

        Assert.Equal($"record:{_estate.Feed.Id}", quick.Records[0].Document.Id);
        Assert.True(quick.Records.Count <= 3);
        Assert.Equal([_estate.Kb31.Id], quick.Knowledge.Select(h => h.Document.Id));
        Assert.Empty(quick.Attachments);
        Assert.Empty(quick.Hosts);
        Assert.DoesNotContain(quick.Records, h => h.Document.Record.IsArchived);
    }

    [Fact]
    public void Each_group_shows_at_most_three()
    {
        using var index = Vitals.Search.Index.SearchIndex.InMemory();
        var systems = Enumerable.Range(1, 5).Select(i => Docs.System($"Payroll {i}")).ToList();
        index.Replace([.. systems.Select(s => s.SystemId)], systems.Select(s => Docs.Record(s)));
        index.Commit(new Vitals.Search.Index.IndexState(Vitals.Search.Index.ISearchIndex.FormatVersion, 0, 0, []));

        Assert.Equal(3, index.Quick("payroll").Records.Count);
    }

    [Theory]
    [InlineData("sqlcl", "sqlclus01-n1.riverton.example", "Host name", "<mark>sqlcl</mark>us01-n1.riverton.example")]
    [InlineData("SQLCLUS01-N1.riverton.example", "sqlclus01-n1.riverton.example", "Host name", "<mark>sqlclus01-n1.riverton.example</mark>")]
    [InlineData("10.20", "10.20.30.41", "IP address", "<mark>10.20</mark>.30.41")]
    public void A_host_name_or_address_is_found_by_its_start(string query, string host, string reason, string snippet)
    {
        var found = Assert.Single(_estate.Index.Quick(query).Hosts);

        Assert.Equal((_estate.Server.Id, host, reason, snippet), (found.Hit.Document.Id, found.Host, found.Hit.Reason, found.Hit.Snippet));
    }

    [Fact]
    public void Hosts_are_looked_for_only_with_one_word()
    {
        Assert.Empty(_estate.Index.Quick("sqlcl riverton").Hosts);
        Assert.Empty(_estate.Index.Quick("\"sqlcl\"").Hosts);
    }

    [Fact]
    public void Nothing_to_find_finds_nothing_and_a_rebuild_is_said()
    {
        _estate.Index.Rebuilding = true;

        var quick = _estate.Index.Quick(" ");

        Assert.True(quick.Rebuilding);
        Assert.Empty(quick.Records);
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS1061: 'SearchIndex' does not contain a definition for 'Quick' and no accessible extension method 'Quick' accepting a first argument of type 'SearchIndex' could be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: Quick results**

In `src/Vitals.Search/Index/ISearchIndex.cs`, replace:

~~~~csharp

    /// <summary>A page of hits for a search, with its counts; see <see cref="SearchIndex.Search"/>.</summary>
    Query.SearchResults Search(Query.SearchRequest request);
}
~~~~

with:

~~~~csharp

    /// <summary>A page of hits for a search, with its counts; see <see cref="SearchIndex.Search"/>.</summary>
    Query.SearchResults Search(Query.SearchRequest request);

    /// <summary>The top bar's quick results; see <see cref="SearchIndex.Quick"/>.</summary>
    Query.QuickResults Quick(string? query);
}
~~~~

In `src/Vitals.Search/Query/SearchRequest.cs`, replace:

~~~~csharp

/// <summary>A page of hits, the total, the counts, and whether the index was being rebuilt (so the results may be incomplete).</summary>
public sealed record SearchResults(IReadOnlyList<SearchHit> Hits, int Total, SearchCounts Counts, bool Rebuilding, int IgnoredWords);
~~~~

with:

~~~~csharp

/// <summary>A page of hits, the total, the counts, and whether the index was being rebuilt (so the results may be incomplete).</summary>
public sealed record SearchResults(IReadOnlyList<SearchHit> Hits, int Total, SearchCounts Counts, bool Rebuilding, int IgnoredWords);

/// <summary>A host name or address found by the start of a word, with the host it matched.</summary>
public sealed record QuickHost(SearchHit Hit, string Host);

/// <summary>
/// The top bar's quick results (sub-project 4 spec 4a, <c>GET search/quick</c>): at most a few of each group, archived
/// records left out: systems and components, knowledge entries, hosts (host names and addresses that start with a
/// one-word query), and attachments.
/// </summary>
public sealed record QuickResults(
    IReadOnlyList<SearchHit> Records,
    IReadOnlyList<SearchHit> Knowledge,
    IReadOnlyList<QuickHost> Hosts,
    IReadOnlyList<SearchHit> Attachments,
    bool Rebuilding)
{
    public static QuickResults Empty(bool rebuilding) => new([], [], [], [], rebuilding);
}
~~~~

Create `src/Vitals.Search/Index/SearchIndex.Quick.cs`:

~~~~csharp
using Lucene.Net.Index;
using Lucene.Net.Search;
using Vitals.Core.Search;
using Vitals.Search.Query;

namespace Vitals.Search.Index;

public sealed partial class SearchIndex
{
    /// <summary>How many of each group the quick results show (spec 4a: "up to 3 matches per group").</summary>
    public const int QuickPerGroup = 3;

    /// <summary>
    /// The quick results for the top bar's box: the best few systems and components, knowledge entries and attachments
    /// for the query, as a search finds them; and, for a one-word query, the field values with a host name or address
    /// starting with it (the whole name first), each with the host it matched.
    /// </summary>
    public QuickResults Quick(string? query)
    {
        var parsed = SearchQueryParser.Parse(query);
        var rebuilding = Rebuilding || !IsOpen;
        if (parsed.IsEmpty)
        {
            return QuickResults.Empty(rebuilding);
        }

        var (built, exact) = QueryBuilder.Build(parsed);
        return Read(
            searcher =>
            {
                // Expanded once for the three groups.
                var expanded = searcher.Rewrite(built);
                IReadOnlyList<SearchHit> Group(params SearchHitKind[] kinds) =>
                    Search(searcher, expanded, exact, new SearchRequest { Kinds = kinds, PageSize = QuickPerGroup }).Hits;

                return new QuickResults(
                    Group(SearchHitKind.System, SearchHitKind.Component),
                    Group(SearchHitKind.KnowledgeEntry),
                    parsed is { Words.Count: 1, Phrases.Count: 0 } ? Hosts(searcher, parsed.Words[0].Trim().ToLowerInvariant()) : [],
                    Group(SearchHitKind.Attachment),
                    rebuilding);
            },
            QuickResults.Empty(rebuilding));
    }

    /// <summary>Field values whose host names or addresses start with <paramref name="start"/>, active records only.</summary>
    private static IReadOnlyList<QuickHost> Hosts(IndexSearcher searcher, string start)
    {
        var query = new BooleanQuery();
        foreach (var kind in new[] { "host:", "ip:" })
        {
            query.Add(new ConstantScoreQuery(new TermQuery(new Term(IndexFields.Exact, kind + start))) { Boost = 2 }, Occur.SHOULD);
            query.Add(new ConstantScoreQuery(new PrefixQuery(new Term(IndexFields.Exact, kind + start))) { Boost = 1 }, Occur.SHOULD);
        }

        var request = new SearchRequest { Kinds = [SearchHitKind.Field], PageSize = QuickPerGroup };
        var ranked = TopFieldCollector.Create(BestFirst, QuickPerGroup, true, true, true, true);
        searcher.Search(query, new FilterCollector(request, ranked));
        return [.. ranked.GetTopDocs().ScoreDocs.Select(scored =>
        {
            var document = IndexFields.FromLucene(searcher.Doc(scored.Doc));
            var term = document.Exact
                .Where(t => t.Term.StartsWith("host:" + start, StringComparison.Ordinal) || t.Term.StartsWith("ip:" + start, StringComparison.Ordinal))
                .OrderBy(t => t.Term.Length)
                .First();
            var host = term.Term[(term.Term.IndexOf(':', StringComparison.Ordinal) + 1)..];
            var escape = Snippets.HtmlEscape.Instance;
            var snippet = $"<mark>{escape.EncodeText(host[..start.Length])}</mark>{escape.EncodeText(host[start.Length..])}";
            return new QuickHost(new SearchHit(document, term.Reason, snippet, host.Length == start.Length, 4), host);
        })];
    }
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   787, Skipped:     0, Total:   787
~~~~

The performance test says what it measured (`--logger "console;verbosity=detailed"` shows it): on the development
machine about a second to index, each query's median under 10 ms for a search and for quick results, and the worst
query under 100 ms.

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Search/Index/ISearchIndex.cs src/Vitals.Search/Index/SearchIndex.Quick.cs src/Vitals.Search/Query/SearchRequest.cs
git add tests/Vitals.Search.Tests/Query/PerformanceTests.cs tests/Vitals.Search.Tests/Query/QuickTests.cs
git commit -q -F - <<'EOF'
feat(search): quick results for the top bar (a few of each group, hosts by their start); the 50 ms budget pinned by a test

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: The endpoints, the searches' rate limit, OpenAPI and the client's types

Decisions 60, 61 and 62. `SearchEndpoints`, `SearchContracts`, `SearchLabels`; the search partition of the rate limiter;
the `kind` filter's values in the document; the endpoints in `EndpointProtectionTests`; the API's test hosts with a
search limit high enough never to get in a test's way; the client's types regenerated.

**Files:**
- Create: `src/Vitals.Api/Contracts/SearchContracts.cs`, `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, `src/Vitals.Api/Search/SearchLabels.cs`
- Modify: `src/Vitals.Api/Http/OpenApiSetup.cs`, `src/Vitals.Api/Http/RequestLimits.cs`, `src/Vitals.Api/Program.cs`
- Generated: `client/src/app/api/schema.d.ts`
- Test: `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/SearchEndpointsTests.cs`, `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
        Assert.Equal("string", QueryParameter("entityType")["schema"]!["type"]!.GetValue<string>());
    }

    private static JsonNode QueryParameter(string name) =>
        Document()["paths"]!["/api/v1/audit"]!["get"]!["parameters"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == name)!;

~~~~

with:

~~~~csharp
        Assert.Equal("string", QueryParameter("entityType")["schema"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void The_searchs_kind_filter_lists_the_kinds_of_hit()
    {
        var kind = Document()["paths"]!["/api/v1/search"]!["get"]!["parameters"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == "kind")!;

        Assert.Equal("array", kind["schema"]!["type"]!.GetValue<string>());
        Assert.Equal(
            new[] { "system", "component", "field", "knowledgeEntry", "attachment" },
            kind["schema"]!["items"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
    }

    private static JsonNode QueryParameter(string name) =>
        Document()["paths"]!["/api/v1/audit"]!["get"]!["parameters"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == name)!;

~~~~

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
        { "GET api/v1/exports/bulk/latest", Policies.CanRead },
        { "GET api/v1/exports/bulk/{id:guid}", Policies.CanRead },
        { "GET api/v1/exports/bulk/{id:guid}/file", Policies.CanRead },
    };

    [Fact]
~~~~

with:

~~~~csharp
        { "GET api/v1/exports/bulk/latest", Policies.CanRead },
        { "GET api/v1/exports/bulk/{id:guid}", Policies.CanRead },
        { "GET api/v1/exports/bulk/{id:guid}/file", Policies.CanRead },
        { "GET api/v1/search", Policies.CanRead },
        { "GET api/v1/search/quick", Policies.CanRead },
        { "POST api/v1/search/rebuild", Policies.CanAdminister },
    };

    [Fact]
~~~~

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

~~~~csharp
        // The launch profiles turn on SpaProxy, and spa.proxy.json is copied next to the tests: never let a test host start the Angular dev server.
        builder.UseSetting(WebHostDefaults.PreventHostingStartupKey, "true");
        builder.UseSetting("Api:Limits:UnsafeRequestsPerWindow", "100000");
        builder.UseSetting("Secrets:ActiveKeyId", SecretKeyId);
        builder.UseSetting($"Secrets:Keys:{SecretKeyId}", SecretKey);
    }
~~~~

with:

~~~~csharp
        // The launch profiles turn on SpaProxy, and spa.proxy.json is copied next to the tests: never let a test host start the Angular dev server.
        builder.UseSetting(WebHostDefaults.PreventHostingStartupKey, "true");
        builder.UseSetting("Api:Limits:UnsafeRequestsPerWindow", "100000");
        builder.UseSetting("Api:Limits:SearchRequestsPerWindow", "100000");
        builder.UseSetting("Secrets:ActiveKeyId", SecretKeyId);
        builder.UseSetting($"Secrets:Keys:{SecretKeyId}", SecretKey);
    }
~~~~

Create `tests/Vitals.Api.Tests/SearchEndpointsTests.cs`:

~~~~csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Http;
using Vitals.Api.Search;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Search;
using Vitals.Search.Index;

namespace Vitals.Api.Tests;

/// <summary>
/// The search endpoints (sub-project 4 spec 4a, 5 and 6): what a hit says, filters and counts, paging, quick results,
/// rebuilding, who may do what, the limits on a query and the rate limit of searches. Each test has a host of its own
/// (its own database and index), so counts are its own.
/// </summary>
public class SearchEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>A host with Harbor HR (alias HHR, class A, Production), its payroll export feed and KB-0001, Riverton ERP (class B), and a runbook.</summary>
    private static async Task<(WebApplicationFactory<Program> Host, ApiSession Reader, JsonObject Harbor, JsonObject Erp)> EstateAsync(WebApplicationFactory<Program> host)
    {
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var harbor = RecordApi.NewSystem(templates.System, "Harbor HR");
        harbor["aliases"] = new JsonArray("HHR");
        harbor["shortDescription"] = "Payroll and HR for county staff";
        harbor["ownerName"] = "Dana Whitfield";
        harbor["values"] = JsonNode.Parse("""{ "environments": [ { "host": "hrapp01.riverton.example", "ips": ["10.20.30.41"], "environment": "Production" } ] }""");
        var created = await editor.Client.PostAsJsonAsync("/api/v1/systems", harbor);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var system = await created.JsonAsync();
        var erp = RecordApi.NewSystem(templates.System, "Riverton ERP");
        erp["classCode"] = "B";
        erp["shortDescription"] = "Payroll totals and the general ledger";
        var erpSystem = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", erp)).JsonAsync();
        var feed = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", new JsonObject { ["name"] = "Payroll export feed", ["templateId"] = templates.Component })).JsonAsync();
        Assert.True((await editor.Client.PostAsJsonAsync($"/api/v1/records/{feed.Id()}/knowledge-entries", new { title = "Payroll export fails with SFTP timeout", solution = "<p>Restore the <strong>RIV-HR-SFTP</strong> rule.</p>" })).IsSuccessStatusCode);
        var file = new ByteArrayContent("Escalate the SFTP timeout to Northwind Bank."u8.ToArray());
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("text/plain");
        using var form = new MultipartFormDataContent { { file, "file", "runbook.txt" } };
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsync($"/api/v1/records/{system.Id()}/attachments", form)).StatusCode);
        await host.Services.GetRequiredService<SearchIndexer>().RunOnceAsync();
        return (host, await ApiSession.WithRoleAsync(host, Roles.Reader), system, erpSystem);
    }

    [Fact]
    public async Task A_reader_searches_and_each_hit_says_what_and_where_it_is_and_why_it_ranked()
    {
        await using var host = factory.With();
        var (_, reader, harbor, _) = await EstateAsync(host);

        var response = await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=hhr");

        var hit = response!["hits"]![0]!;
        Assert.Equal(("system", "Harbor HR", "Alias", "<mark>HHR</mark>"), (hit["kind"]!.GetValue<string>(), hit["title"]!.GetValue<string>(), hit["reason"]!.GetValue<string>(), hit["snippet"]!.GetValue<string>()));
        Assert.Equal(
            (harbor.Id(), "system", harbor.Id(), "A", false),
            (hit["record"]!.Id(), hit["record"]!["kind"]!.GetValue<string>(), hit["record"]!["systemId"]!.GetValue<Guid>(), hit["record"]!["classCode"]!.GetValue<string>(), hit["record"]!["isArchived"]!.GetValue<bool>()));
        Assert.Equal((1, 25, false, 0), (response["page"]!.GetValue<int>(), response["pageSize"]!.GetValue<int>(), response["rebuilding"]!.GetValue<bool>(), response["ignoredWords"]!.GetValue<int>()));
    }

    [Fact]
    public async Task Knowledge_entries_hosts_and_attachments_say_where_they_matched()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        var entry = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=KB-0001"))!["hits"]![0]!;
        var server = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=10.20.30.41"))!["hits"]![0]!;
        var page = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=northwind"))!["hits"]![0]!;

        Assert.Equal(("knowledgeEntry", "KB number", "KB-0001", "Payroll export feed"), (entry["kind"]!.GetValue<string>(), entry["reason"]!.GetValue<string>(), entry["knowledge"]!["displayNumber"]!.GetValue<string>(), entry["record"]!["name"]!.GetValue<string>()));
        Assert.Equal(("field", "IP address", "environments", "server", true), (server["kind"]!.GetValue<string>(), server["reason"]!.GetValue<string>(), server["field"]!["key"]!.GetValue<string>(), server["field"]!["type"]!.GetValue<string>(), server["exact"]!.GetValue<bool>()));
        Assert.Equal(("attachment", "In runbook.txt", "runbook.txt", 1), (page["kind"]!.GetValue<string>(), page["reason"]!.GetValue<string>(), page["attachment"]!["fileName"]!.GetValue<string>(), page["attachment"]!["page"]!.GetValue<int>()));
    }

    [Fact]
    public async Task Filters_narrow_the_hits_and_counts_say_what_each_value_holds()
    {
        await using var host = factory.With();
        var (_, reader, _, erp) = await EstateAsync(host);

        var response = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=payroll&class=B&kind=system&kind=field"))!;

        Assert.Equal([erp.Id()], response["hits"]!.AsArray().Select(h => h!["record"]!.Id()));
        var counts = response["counts"]!;
        Assert.Equal(
            [("A", "A", 1), ("B", "B", 1), ("C", "C", 0), ("D", "D", 0)],
            counts["class"]!.AsArray().Select(c => (c!["value"]!.GetValue<string>(), c["label"]!.GetValue<string>(), c["count"]!.GetValue<int>())));
        Assert.Equal(
            [("system", "System", 1), ("component", "Component", 0), ("field", "Field", 0), ("knowledgeEntry", "Knowledge entry", 0), ("attachment", "Attachment", 0)],
            counts["kind"]!.AsArray().Select(c => (c!["value"]!.GetValue<string>(), c["label"]!.GetValue<string>(), c["count"]!.GetValue<int>())));
        Assert.Equal(["Development", "Production"], counts["environment"]!.AsArray().Select(c => c!["value"]!.GetValue<string>()));
        Assert.Equal([("active", 1), ("archived", 0)], counts["archived"]!.AsArray().Select(c => (c!["value"]!.GetValue<string>(), c["count"]!.GetValue<int>())));
        Assert.Contains(counts["template"]!.AsArray(), c => c!["label"]!.GetValue<string>() == "Vended System");
    }

    [Fact]
    public async Task Archived_records_are_found_only_when_asked_for()
    {
        await using var host = factory.With();
        var (_, reader, _, erp) = await EstateAsync(host);
        var admin = await ApiSession.AdminAsync(host);
        Assert.True((await admin.Client.DeleteAsync($"/api/v1/systems/{erp.Id()}")).IsSuccessStatusCode);
        await host.Services.GetRequiredService<SearchIndexer>().RunOnceAsync();

        var active = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=ledger"))!;
        var all = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=ledger&archived=true"))!;

        Assert.Empty(active["hits"]!.AsArray());
        Assert.Equal(1, active["counts"]!["archived"]![1]!["count"]!.GetValue<int>());
        Assert.True(Assert.Single(all["hits"]!.AsArray())!["record"]!["isArchived"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Results_come_a_page_at_a_time()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        var all = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=payroll&pageSize=100"))!;
        var second = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=payroll&page=2&pageSize=1"))!;

        Assert.True(all["total"]!.GetValue<int>() >= 3);
        Assert.Equal(all["hits"]![1]!["id"]!.GetValue<string>(), Assert.Single(second["hits"]!.AsArray())!["id"]!.GetValue<string>());
        Assert.Equal(all["total"]!.GetValue<int>(), second["total"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("q", "?q={long}", "Use at most 200 characters.")]
    [InlineData("pageSize", "?q=harbor&pageSize=101", "Use a page size from 1 to 100.")]
    [InlineData("page", "?q=harbor&page=0", "Use a page number of 1 or more.")]
    [InlineData("page", "?q=harbor&page=41", "Only the first 1,000 results can be paged through. Narrow the search.")]
    [InlineData("kind", "?q=harbor&kind=secret", "Use system, component, field, knowledgeEntry or attachment.")]
    [InlineData("template", "?q=harbor&template=vended", "Use the ids of templates.")]
    public async Task A_search_out_of_bounds_is_a_validation_problem(string path, string query, string message)
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var errors = await (await reader.Client.GetAsync("/api/v1/search" + query.Replace("{long}", new string('a', 201), StringComparison.Ordinal))).ErrorsAsync();

        Assert.Equal([message], errors[path]);
    }

    [Fact]
    public async Task Quick_results_give_a_few_of_each_group()
    {
        await using var host = factory.With();
        var (_, reader, harbor, _) = await EstateAsync(host);

        var quick = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrapp"))!;
        var words = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=payroll"))!;

        var found = Assert.Single(quick["hosts"]!.AsArray())!;
        Assert.Equal(("hrapp01.riverton.example", harbor.Id(), "<mark>hrapp</mark>01.riverton.example"), (found["host"]!.GetValue<string>(), found["hit"]!["record"]!.Id(), found["hit"]!["snippet"]!.GetValue<string>()));
        var records = words["records"]!.AsArray().Select(h => h!["title"]!.GetValue<string>()).ToList();
        Assert.Equal("Payroll export feed", records[0]);
        Assert.Equal(["Harbor HR", "Riverton ERP"], records.Skip(1).Order());
        Assert.Single(words["knowledge"]!.AsArray());
        Assert.False(words["rebuilding"]!.GetValue<bool>());
        Assert.Equal(["q"], (await (await reader.Client.GetAsync($"/api/v1/search/quick?q={new string('a', 201)}")).ErrorsAsync()).Keys);
    }

    [Fact]
    public async Task While_the_index_is_rebuilt_searches_say_so()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);
        host.Services.GetRequiredService<ISearchIndex>().Rebuilding = true;

        Assert.True((await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=harbor"))!["rebuilding"]!.GetValue<bool>());
        Assert.True((await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=harbor"))!["rebuilding"]!.GetValue<bool>());
    }

    [Fact]
    public async Task An_administrator_asks_every_server_to_rebuild_and_it_is_audited()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);
        var admin = await ApiSession.AdminAsync(host);
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PostAsync("/api/v1/search/rebuild", null)).StatusCode);
        var response = await admin.Client.PostAsync("/api/v1/search/rebuild", null);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(1, (await response.JsonAsync())["generation"]!.GetValue<long>());
        await host.Services.GetRequiredService<SearchIndexer>().RunOnceAsync();
        Assert.Equal(1, host.Services.GetRequiredService<ISearchIndex>().State!.Generation);
        Assert.Equal("Harbor HR", (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=harbor"))!["hits"]![0]!["title"]!.GetValue<string>());
        using var scope = host.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().AuditEvents.AnyAsync(e => e.EntityType == AuditEntityTypes.Setting && e.EntityId == SearchFeed.GenerationKey));
    }

    [Fact]
    public async Task Searches_have_a_rate_limit_of_their_own()
    {
        await using var host = factory.With(("Api:Limits:SearchRequestsPerWindow", "2"), ("Api:Limits:UnsafeRequestsPerWindow", "2"));
        var reader = await ApiSession.WithRoleAsync(host, Roles.Reader);

        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync("/api/v1/search?q=harbor")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync("/api/v1/search/quick?q=harbor")).StatusCode);
        var refused = await reader.Client.GetAsync("/api/v1/search?q=harbor");

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal(RequestLimits.TooManySearchesTitle, (await refused.JsonAsync())["title"]!.GetValue<string>());
        Assert.NotNull(refused.Headers.RetryAfter);

        // Changes are counted apart: the reader's searches used up don't stop a change.
        Assert.True((await reader.Client.PutAsJsonAsync("/api/v1/me/preferences", new { theme = "dark" })).IsSuccessStatusCode);
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0117: 'RequestLimits' does not contain a definition for 'TooManySearchesTitle' 
~~~~

- [ ] **Step 3: The endpoints, the contracts, the labels and the limit**

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

~~~~csharp
                }

                ListAuditFilters(operation, metadata);
                return Task.CompletedTask;
            });
        });
~~~~

with:

~~~~csharp
                }

                ListAuditFilters(operation, metadata);
                ListSearchKinds(operation, metadata);
                return Task.CompletedTask;
            });
        });
~~~~

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

~~~~csharp
        }
    }

    /// <summary>What the document says about a few specific types, beyond what the framework generates.</summary>
    private static void Describe(OpenApiSchema schema, Type type)
    {
~~~~

with:

~~~~csharp
        }
    }

    /// <summary>The search's <c>kind</c> filter lists the kinds of hit it accepts; it stays strings in the handler, so a wrong one gets a 400 that says what to use.</summary>
    private static void ListSearchKinds(OpenApiOperation operation, IEnumerable<object> metadata)
    {
        if (metadata.OfType<IEndpointNameMetadata>().FirstOrDefault()?.EndpointName != SearchEndpoints.SearchName || operation.Parameters is null)
        {
            return;
        }

        foreach (var parameter in operation.Parameters.OfType<OpenApiParameter>().Where(p => p.Name == "kind"))
        {
            parameter.Schema = new OpenApiSchema
            {
                Type = JsonSchemaType.Array,
                Items = new OpenApiSchema
                {
                    Type = JsonSchemaType.String,
                    Enum = [.. Enum.GetNames<Core.Search.SearchHitKind>().Select(n => (JsonNode)JsonValue.Create(JsonNamingPolicy.CamelCase.ConvertName(n))!)],
                },
            };
        }
    }

    /// <summary>What the document says about a few specific types, beyond what the framework generates.</summary>
    private static void Describe(OpenApiSchema schema, Type type)
    {
~~~~

In `src/Vitals.Api/Http/RequestLimits.cs`, replace:

~~~~csharp
    /// <summary>Unsafe requests (POST, PUT, PATCH, DELETE) to /api/v1 one user, or one address when signed out, may make per window.</summary>
    public int UnsafeRequestsPerWindow { get; set; } = 120;

    public int WindowSeconds { get; set; } = 60;
}

~~~~

with:

~~~~csharp
    /// <summary>Unsafe requests (POST, PUT, PATCH, DELETE) to /api/v1 one user, or one address when signed out, may make per window.</summary>
    public int UnsafeRequestsPerWindow { get; set; } = 120;

    /// <summary>
    /// Searches (<c>GET search</c> and <c>GET search/quick</c>) one user may make per window, counted apart from
    /// changes: quick results ask as a person types, a few times a second at most.
    /// </summary>
    public int SearchRequestsPerWindow { get; set; } = 300;

    public int WindowSeconds { get; set; } = 60;
}

~~~~

In `src/Vitals.Api/Http/RequestLimits.cs`, replace:

~~~~csharp
/// </summary>
public sealed record BodySizeLimit(long MaxBytes, string TooLargeTitle);

/// <summary>
/// The request body size limit and the rate limit on unsafe requests (design log, "Rich text is parsed under a time
/// budget"). Both apply under /api/v1 only. Reads are never rate limited. An endpoint with <see cref="BodySizeLimit"/>
/// metadata has that limit instead of the API's.
/// </summary>
public static class RequestLimits
{
    public const string ApiPath = "/api/v1";
    public const string TooManyTitle = "Too many changes in a short time. Wait a moment and try again.";

    /// <summary>The 413 message. The figure is formatted the same way whatever the server's culture.</summary>
    public static string TooLargeTitle(long limitBytes) =>
        string.Create(CultureInfo.InvariantCulture, $"The request is larger than the limit of {limitBytes / 1024:N0} KB.");
~~~~

with:

~~~~csharp
/// </summary>
public sealed record BodySizeLimit(long MaxBytes, string TooLargeTitle);

/// <summary>Endpoint metadata: the endpoint is a search, rate limited with the other searches (sub-project 4 spec 5).</summary>
public sealed record SearchRateLimit;

/// <summary>
/// The request body size limit and the rate limit on unsafe requests (design log, "Rich text is parsed under a time
/// budget"). Both apply under /api/v1 only. Reads are never rate limited, but for searches, which have a limit of their
/// own (<see cref="SearchRateLimit"/>). An endpoint with <see cref="BodySizeLimit"/> metadata has that limit instead of
/// the API's.
/// </summary>
public static class RequestLimits
{
    public const string ApiPath = "/api/v1";
    public const string TooManyTitle = "Too many changes in a short time. Wait a moment and try again.";

    public const string TooManySearchesTitle = "Too many searches in a short time. Wait a moment and try again.";

    /// <summary>The 413 message. The figure is formatted the same way whatever the server's culture.</summary>
    public static string TooLargeTitle(long limitBytes) =>
        string.Create(CultureInfo.InvariantCulture, $"The request is larger than the limit of {limitBytes / 1024:N0} KB.");
~~~~

In `src/Vitals.Api/Http/RequestLimits.cs`, replace:

~~~~csharp
            .BindConfiguration(ApiLimitsOptions.Section)
            .Validate(o => o.MaxRequestBodyBytes >= 1024, $"{ApiLimitsOptions.Section}:MaxRequestBodyBytes must be at least 1024.")
            .Validate(o => o.UnsafeRequestsPerWindow >= 1, $"{ApiLimitsOptions.Section}:UnsafeRequestsPerWindow must be at least 1.")
            .Validate(o => o.WindowSeconds >= 1, $"{ApiLimitsOptions.Section}:WindowSeconds must be at least 1.")
            .ValidateOnStart();

~~~~

with:

~~~~csharp
            .BindConfiguration(ApiLimitsOptions.Section)
            .Validate(o => o.MaxRequestBodyBytes >= 1024, $"{ApiLimitsOptions.Section}:MaxRequestBodyBytes must be at least 1024.")
            .Validate(o => o.UnsafeRequestsPerWindow >= 1, $"{ApiLimitsOptions.Section}:UnsafeRequestsPerWindow must be at least 1.")
            .Validate(o => o.SearchRequestsPerWindow >= 1, $"{ApiLimitsOptions.Section}:SearchRequestsPerWindow must be at least 1.")
            .Validate(o => o.WindowSeconds >= 1, $"{ApiLimitsOptions.Section}:WindowSeconds must be at least 1.")
            .ValidateOnStart();

~~~~

In `src/Vitals.Api/Http/RequestLimits.cs`, replace:

~~~~csharp
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                await WriteProblemAsync(context.HttpContext, StatusCodes.Status429TooManyRequests, TooManyTitle);
            };
        });
        services.AddOptions<RateLimiterOptions>()
~~~~

with:

~~~~csharp
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                await WriteProblemAsync(
                    context.HttpContext,
                    StatusCodes.Status429TooManyRequests,
                    IsSearch(context.HttpContext) ? TooManySearchesTitle : TooManyTitle);
            };
        });
        services.AddOptions<RateLimiterOptions>()
~~~~

In `src/Vitals.Api/Http/RequestLimits.cs`, replace:

~~~~csharp
    public static (long Bytes, string Title) LimitFor(Endpoint? endpoint, long apiLimit) =>
        endpoint?.Metadata.GetMetadata<BodySizeLimit>() is { } own ? (own.MaxBytes, own.TooLargeTitle) : (apiLimit, TooLargeTitle(apiLimit));

    private static PartitionedRateLimiter<HttpContext> CreateLimiter(ApiLimitsOptions limits) =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            IsUnsafeApiRequest(context.Request)
                ? RateLimitPartition.GetFixedWindowLimiter(PartitionKey(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.UnsafeRequestsPerWindow,
                    Window = TimeSpan.FromSeconds(limits.WindowSeconds),
                    QueueLimit = 0,
                })
                : RateLimitPartition.GetNoLimiter(string.Empty));

    private static bool IsUnsafeApiRequest(HttpRequest request) =>
        request.Path.StartsWithSegments(ApiPath)
~~~~

with:

~~~~csharp
    public static (long Bytes, string Title) LimitFor(Endpoint? endpoint, long apiLimit) =>
        endpoint?.Metadata.GetMetadata<BodySizeLimit>() is { } own ? (own.MaxBytes, own.TooLargeTitle) : (apiLimit, TooLargeTitle(apiLimit));

    /// <summary>Unsafe requests share one limit a user, searches another; other reads have none.</summary>
    private static PartitionedRateLimiter<HttpContext> CreateLimiter(ApiLimitsOptions limits) =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            IsUnsafeApiRequest(context.Request) ? Window(PartitionKey(context), limits.UnsafeRequestsPerWindow, limits)
            : IsSearch(context) ? Window($"search:{PartitionKey(context)}", limits.SearchRequestsPerWindow, limits)
            : RateLimitPartition.GetNoLimiter(string.Empty));

    private static RateLimitPartition<string> Window(string key, int permits, ApiLimitsOptions limits) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = TimeSpan.FromSeconds(limits.WindowSeconds),
            QueueLimit = 0,
        });

    private static bool IsSearch(HttpContext context) => context.GetEndpoint()?.Metadata.GetMetadata<SearchRateLimit>() is not null;

    private static bool IsUnsafeApiRequest(HttpRequest request) =>
        request.Path.StartsWithSegments(ApiPath)
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
api.MapExportEndpoints();
api.MapExportThemeEndpoints();
api.MapBulkExportEndpoints();

// The published Angular client, for every other path that has no file extension.
app.MapVitalsSpa();
~~~~

with:

~~~~csharp
api.MapExportEndpoints();
api.MapExportThemeEndpoints();
api.MapBulkExportEndpoints();
api.MapSearchEndpoints();

// The published Angular client, for every other path that has no file extension.
app.MapVitalsSpa();
~~~~

Create `src/Vitals.Api/Contracts/SearchContracts.cs`:

~~~~csharp
using Vitals.Api.Search;
using Vitals.Core.Search;
using Vitals.Data.Records;
using Vitals.Search.Query;

namespace Vitals.Api.Contracts;

/// <summary>
/// The record a hit belongs to (sub-project 4 spec 4a: "the record (id, name, kind, system, class)"), with its parent
/// component for a sub-component, and whether it is archived.
/// </summary>
/// <param name="ClassCode">A system's class, or a component's system's, in the lookup's spelling.</param>
public sealed record SearchRecordResponse(
    Guid Id,
    string Name,
    RecordKind Kind,
    Guid SystemId,
    string SystemName,
    Guid? ParentComponentId,
    string? ParentComponentName,
    string? ClassCode,
    bool IsArchived);

/// <summary>Where a field hit is: the field, its section, its type (an item's own type for a list), and the item.</summary>
public sealed record SearchFieldResponse(string Key, string Label, string? Section, string Type, Guid? ItemId);

public sealed record SearchKnowledgeResponse(Guid Id, long Number, string DisplayNumber);

/// <summary>Where an attachment hit is: the file, and the page, sheet or slide (none for a match on its name).</summary>
/// <param name="PageName">A sheet's name.</param>
public sealed record SearchAttachmentResponse(Guid Id, string FileName, int? Page, string? PageName);

/// <summary>
/// One hit (sub-project 4 spec 4a): what it is, its title, its record, where the match was, a snippet, why it ranked,
/// whether an exact term matched, and its strength next to the best hit (1 to 4).
/// </summary>
/// <param name="Snippet">HTML: the text is escaped, and only <c>&lt;mark&gt;</c> elements are added, around the matches.</param>
/// <param name="Reason">"Name", "Alias", "Host name", "KB title", "In Servers", "In runbook.pdf, page 3" and the like.</param>
public sealed record SearchHitResponse(
    string Id,
    SearchHitKind Kind,
    string Title,
    SearchRecordResponse Record,
    SearchFieldResponse? Field,
    SearchKnowledgeResponse? Knowledge,
    SearchAttachmentResponse? Attachment,
    string Snippet,
    string Reason,
    bool Exact,
    int Strength)
{
    public static SearchHitResponse From(SearchHit hit, SearchLabels labels)
    {
        var document = hit.Document;
        var record = document.Record;
        return new SearchHitResponse(
            document.Id,
            document.Kind,
            document.Title,
            new SearchRecordResponse(
                record.Id,
                record.Name,
                record.IsSystem ? RecordKind.System : RecordKind.Component,
                record.SystemId,
                record.SystemName,
                record.ParentComponentId,
                record.ParentComponentName,
                labels.ClassCode(record.ClassCode),
                record.IsArchived),
            document.Field is { } field ? new SearchFieldResponse(field.Key, field.Label, field.Section, field.Type, field.ItemId) : null,
            document.Knowledge is { } entry ? new SearchKnowledgeResponse(entry.Id, entry.Number, entry.DisplayNumber) : null,
            document.Attachment is { } file ? new SearchAttachmentResponse(file.Id, file.FileName, file.Page > 0 ? file.Page : null, file.PageName) : null,
            hit.Snippet,
            hit.Reason,
            hit.Exact,
            hit.Strength);
    }
}

/// <summary>A filter's value, how people read it, and how many hits have it.</summary>
public sealed record SearchCountResponse(string Value, string Label, int Count);

/// <summary>
/// The hits for each value of each filter: counted with the query and every other filter, but not the filter's own.
/// Kinds, types, classes and environments list every value (with 0 when no hit has it), templates every template in
/// use or with hits, owners the owners with hits; <c>archived</c> is <c>active</c> and <c>archived</c>.
/// </summary>
public sealed record SearchCountsResponse(
    IReadOnlyList<SearchCountResponse> Kind,
    IReadOnlyList<SearchCountResponse> Type,
    IReadOnlyList<SearchCountResponse> Class,
    IReadOnlyList<SearchCountResponse> Template,
    IReadOnlyList<SearchCountResponse> Owner,
    IReadOnlyList<SearchCountResponse> Environment,
    IReadOnlyList<SearchCountResponse> Archived);

/// <summary>
/// <c>GET search</c>: a page of hits, best first, the total, the counts, and whether this server's index is being
/// rebuilt (the results may then be incomplete).
/// </summary>
/// <param name="IgnoredWords">Words and phrases past the sixteenth, which the search left out.</param>
public sealed record SearchResponse(
    IReadOnlyList<SearchHitResponse> Hits,
    int Total,
    int Page,
    int PageSize,
    SearchCountsResponse Counts,
    bool Rebuilding,
    int IgnoredWords);

/// <summary>A host name or address that starts with the query, and the hit it is in.</summary>
public sealed record QuickHostResponse(string Host, SearchHitResponse Hit);

/// <summary><c>GET search/quick</c>: up to three of each group for the top bar's box.</summary>
public sealed record QuickSearchResponse(
    IReadOnlyList<SearchHitResponse> Records,
    IReadOnlyList<SearchHitResponse> Knowledge,
    IReadOnlyList<QuickHostResponse> Hosts,
    IReadOnlyList<SearchHitResponse> Attachments,
    bool Rebuilding);

/// <summary><c>POST search/rebuild</c>: the rebuild generation every server's index will be rebuilt to.</summary>
public sealed record SearchRebuildResponse(long Generation);
~~~~

Create `src/Vitals.Api/Endpoints/SearchEndpoints.cs`:

~~~~csharp
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Api.Search;
using Vitals.Core.Fields;
using Vitals.Core.Search;
using Vitals.Data;
using Vitals.Data.Search;
using Vitals.Search.Index;
using Vitals.Search.Query;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Search (sub-project 4 spec 4a): <c>GET search</c> and <c>GET search/quick</c> for everyone who can read, answered
/// from this server's own index, and <c>POST search/rebuild</c> for Administrators, which asks every server to rebuild
/// its index (raising the shared rebuild generation, audited as a setting change). Searches have a rate limit of their
/// own (<c>Api:Limits:SearchRequestsPerWindow</c>).
/// </summary>
public static class SearchEndpoints
{
    public const string SearchName = "Search";

    /// <summary>The most values one filter takes.</summary>
    public const int MaxFilterValues = 50;

    private static readonly IReadOnlyDictionary<string, SearchHitKind> Kinds =
        Enum.GetValues<SearchHitKind>().ToDictionary(k => JsonNamingPolicy.CamelCase.ConvertName(k.ToString()), k => k, StringComparer.OrdinalIgnoreCase);

    public static RouteGroupBuilder MapSearchEndpoints(this RouteGroupBuilder api)
    {
        var search = api.MapGroup("/search").WithTags("Search");

        search.MapGet("", async (
                    ISearchIndex index,
                    VitalsDbContext db,
                    CancellationToken cancellationToken,
                    string? q = null,
                    string[]? kind = null,
                    string[]? type = null,
                    [FromQuery(Name = "class")] string[]? classes = null,
                    string[]? template = null,
                    string[]? owner = null,
                    string[]? environment = null,
                    bool archived = false,
                    int page = 1,
                    int pageSize = 25) =>
                {
                    var errors = new List<FieldError>();
                    CheckQuery(q, errors);
                    if (page < 1)
                    {
                        errors.Add(new FieldError("page", "Use a page number of 1 or more."));
                    }

                    if (pageSize is < 1 or > SearchRequest.MaxPageSize)
                    {
                        errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {SearchRequest.MaxPageSize}."));
                    }
                    else if (page >= 1 && (long)page * pageSize > SearchRequest.MaxResults)
                    {
                        errors.Add(new FieldError("page", string.Create(CultureInfo.InvariantCulture, $"Only the first {SearchRequest.MaxResults:N0} results can be paged through. Narrow the search.")));
                    }

                    var kinds = Values("kind", kind, errors).Select(k => Kinds.TryGetValue(k, out var known) ? known : (SearchHitKind?)null).ToList();
                    if (kinds.Contains(null))
                    {
                        errors.Add(new FieldError("kind", $"Use {string.Join(", ", Kinds.Keys.SkipLast(1))} or {Kinds.Keys.Last()}."));
                    }

                    var templates = Values("template", template, errors).Select(t => Guid.TryParse(t, out var id) ? id : (Guid?)null).ToList();
                    if (templates.Contains(null))
                    {
                        errors.Add(new FieldError("template", "Use the ids of templates."));
                    }

                    var request = new SearchRequest
                    {
                        Query = q,
                        Kinds = [.. kinds.OfType<SearchHitKind>()],
                        Types = Values("type", type, errors),
                        Classes = Values("class", classes, errors),
                        Templates = [.. templates.OfType<Guid>()],
                        Owners = Values("owner", owner, errors),
                        Environments = Values("environment", environment, errors),
                        IncludeArchived = archived,
                        Page = page,
                        PageSize = pageSize,
                    };
                    if (errors.Count > 0)
                    {
                        return ApiResults.ValidationProblem(errors);
                    }

                    var results = index.Search(request);
                    var labels = await SearchLabels.LoadAsync(db, cancellationToken);
                    return TypedResults.Ok(new SearchResponse(
                        [.. results.Hits.Select(h => SearchHitResponse.From(h, labels))],
                        results.Total,
                        page,
                        pageSize,
                        labels.Counts(results.Counts),
                        results.Rebuilding,
                        results.IgnoredWords));
                })
            .WithMetadata(new SearchRateLimit())
            .Produces<SearchResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithName(SearchName)
            .WithSummary("Searches every system, component, field value, knowledge entry and attachment, best match first. q: words (typos and partial words forgiven from 4 letters), \"quoted phrases\" and -excluded words, at most 200 characters; host names, IP addresses, KB numbers and thumbprints are matched exactly, first. Filters (each may repeat; any of its values, all filters together): kind (system, component, field, knowledgeEntry, attachment), type, class, template (ids), owner, environment; archived=true includes archived records. Counts per filter value, and rebuilding when this server's index is being rebuilt.");

        search.MapGet("/quick", async (ISearchIndex index, VitalsDbContext db, CancellationToken cancellationToken, string? q = null) =>
                {
                    var errors = new List<FieldError>();
                    CheckQuery(q, errors);
                    if (errors.Count > 0)
                    {
                        return ApiResults.ValidationProblem(errors);
                    }

                    var quick = index.Quick(q);
                    var labels = await SearchLabels.LoadAsync(db, cancellationToken);
                    return TypedResults.Ok(new QuickSearchResponse(
                        [.. quick.Records.Select(h => SearchHitResponse.From(h, labels))],
                        [.. quick.Knowledge.Select(h => SearchHitResponse.From(h, labels))],
                        [.. quick.Hosts.Select(h => new QuickHostResponse(h.Host, SearchHitResponse.From(h.Hit, labels)))],
                        [.. quick.Attachments.Select(h => SearchHitResponse.From(h, labels))],
                        quick.Rebuilding));
                })
            .WithMetadata(new SearchRateLimit())
            .Produces<QuickSearchResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithName("QuickSearch")
            .WithSummary("The top bar's quick results: up to 3 systems and components, knowledge entries, hosts (host names and addresses starting with a one-word q) and attachments; archived records are left out.");

        search.MapPost("/rebuild", async (SearchFeed feed, CancellationToken cancellationToken) =>
                TypedResults.Accepted((string?)null, new SearchRebuildResponse(await feed.RaiseGenerationAsync(cancellationToken))))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<SearchRebuildResponse>(StatusCodes.Status202Accepted)
            .WithName("RebuildSearch")
            .WithSummary("Asks every server to rebuild its search index from the database (each does within a few seconds, then catches up). Searches meanwhile answer from what is there and say rebuilding.");

        return api;
    }

    private static void CheckQuery(string? q, List<FieldError> errors)
    {
        if (q?.Length > SearchQueryParser.MaxLength)
        {
            errors.Add(new FieldError("q", $"Use at most {SearchQueryParser.MaxLength} characters."));
        }
    }

    /// <summary>A filter's values, trimmed, blanks dropped; at most <see cref="MaxFilterValues"/>, each at most 200 characters.</summary>
    private static List<string> Values(string name, string[]? values, List<FieldError> errors)
    {
        var kept = (values ?? []).Select(v => v?.Trim() ?? string.Empty).Where(v => v.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (kept.Count > MaxFilterValues)
        {
            errors.Add(new FieldError(name, $"Use at most {MaxFilterValues} values."));
        }
        else if (kept.Any(v => v.Length > 200))
        {
            errors.Add(new FieldError(name, "Use at most 200 characters a value."));
        }

        return kept;
    }
}
~~~~

Create `src/Vitals.Api/Search/SearchLabels.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Contracts;
using Vitals.Core.Search;
using Vitals.Data;
using Vitals.Data.Lookups;
using Vitals.Search.Index;
using Vitals.Search.Query;

namespace Vitals.Api.Search;

/// <summary>
/// What people read for the values search filters by: the lookups' codes and labels (types, classes, environments),
/// templates' names, and the kinds of hit. The index holds codes in lower case, so they are matched ignoring case.
/// </summary>
public sealed class SearchLabels
{
    private static readonly IReadOnlyDictionary<SearchHitKind, string> KindLabels = new Dictionary<SearchHitKind, string>
    {
        [SearchHitKind.System] = "System",
        [SearchHitKind.Component] = "Component",
        [SearchHitKind.Field] = "Field",
        [SearchHitKind.KnowledgeEntry] = "Knowledge entry",
        [SearchHitKind.Attachment] = "Attachment",
    };

    private readonly Dictionary<string, List<(string Code, string Label)>> _lookups;
    private readonly List<(Guid Id, string Name, bool IsArchived)> _templates;

    private SearchLabels(Dictionary<string, List<(string Code, string Label)>> lookups, List<(Guid Id, string Name, bool IsArchived)> templates)
    {
        _lookups = lookups;
        _templates = templates;
    }

    public static async Task<SearchLabels> LoadAsync(VitalsDbContext db, CancellationToken cancellationToken)
    {
        var lookups = await db.LookupValues
            .AsNoTracking()
            .Where(l => l.Category == LookupCategories.SystemType || l.Category == LookupCategories.SystemClass || l.Category == LookupCategories.Environment)
            .OrderBy(l => l.SortOrder)
            .Select(l => new { l.Category, l.Code, l.Label })
            .ToListAsync(cancellationToken);
        var templates = await db.Templates.AsNoTracking().Select(t => new { t.Id, t.Name, t.IsArchived }).ToListAsync(cancellationToken);
        return new SearchLabels(
            lookups.GroupBy(l => l.Category).ToDictionary(g => g.Key, g => g.Select(l => (l.Code, l.Label)).ToList()),
            [.. templates.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).Select(t => (t.Id, t.Name, t.IsArchived))]);
    }

    /// <summary>A class code in the lookup's spelling ("a" is "A").</summary>
    public string? ClassCode(string? code) =>
        code is null ? null : Find(LookupCategories.SystemClass, code)?.Code ?? code;

    public SearchCountsResponse Counts(SearchCounts counts) => new(
        [.. counts.Kinds.Select(c => new SearchCountResponse(c.Value, KindLabels[Enum.GetValues<SearchHitKind>().First(k => IndexFields.KindName(k) == c.Value)], c.Count))],
        Coded(LookupCategories.SystemType, counts.Types),
        Coded(LookupCategories.SystemClass, counts.Classes),
        [.. Templates(counts.Templates)],
        [.. counts.Owners.Select(c => new SearchCountResponse(c.Value, c.Value, c.Count))],
        Coded(LookupCategories.Environment, counts.Environments),
        [new("active", "Active", counts.Active), new("archived", "Archived", counts.Archived)]);

    /// <summary>Every code of the category in its order, with its count (0 when none), then any code the hits hold that the lookups don't.</summary>
    private List<SearchCountResponse> Coded(string category, IReadOnlyList<SearchCount> counts)
    {
        var byValue = counts.ToDictionary(c => c.Value, c => c.Count, StringComparer.OrdinalIgnoreCase);
        var known = _lookups.GetValueOrDefault(category) ?? [];
        return
        [
            .. known.Select(l => new SearchCountResponse(l.Code, l.Label, byValue.GetValueOrDefault(l.Code))),
            .. counts.Where(c => !known.Any(l => l.Code.Equals(c.Value, StringComparison.OrdinalIgnoreCase))).Select(c => new SearchCountResponse(c.Value, c.Value, c.Count)),
        ];
    }

    /// <summary>Every template in use (archived ones only when hits have them), by name.</summary>
    private IEnumerable<SearchCountResponse> Templates(IReadOnlyList<SearchCount> counts)
    {
        var byValue = counts.ToDictionary(c => c.Value, c => c.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var (id, name, isArchived) in _templates)
        {
            var count = byValue.GetValueOrDefault(id.ToString());
            if (!isArchived || count > 0)
            {
                yield return new SearchCountResponse(id.ToString(), name, count);
            }
        }
    }

    private (string Code, string Label)? Find(string category, string code) =>
        _lookups.GetValueOrDefault(category)?.FirstOrDefault(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase)) is { Code: not null } found ? found : null;
}
~~~~

- [ ] **Step 4: Regenerate the client's types**

Run:

~~~~bash
dotnet build src/Vitals.Api 2>&1 | grep -E "Error\(s\)"
(cd client && npm ci > /dev/null 2>&1 && npm run generate:api 2>&1 | tail -1 | sed -E "s#^Wrote .*/client/#Wrote client/#" && npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
    0 Error(s)
Wrote client/src/app/api/schema.d.ts
src/app/api/schema.d.ts matches the API.
~~~~

`schema.d.ts` gains the three operations and their schemas (`SearchResponse`, `SearchHitResponse`, `SearchHitKind`,
`QuickSearchResponse` and the rest).

- [ ] **Step 5: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   806, Skipped:     0, Total:   806
~~~~

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Contracts/SearchContracts.cs src/Vitals.Api/Endpoints/SearchEndpoints.cs src/Vitals.Api/Http/OpenApiSetup.cs src/Vitals.Api/Http/RequestLimits.cs src/Vitals.Api/Program.cs src/Vitals.Api/Search/SearchLabels.cs
git add tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/SearchEndpointsTests.cs tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs
git commit -q -F - <<'EOF'
feat(api): GET search and GET search/quick for readers, POST search/rebuild for Administrators; searches rate limited apart; client types regenerated

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 5: Search on real servers

Spec 4 section 6's tests across servers, through the endpoints: two servers on one file database give the same answers
(the hits as a set, since equal scores on two indexes may tie differently, their snippets and reasons, the counts) and
the same quick results; a rebuild asked on one server is done by both; a damaged index is rebuilt when VITALS starts
and answers as before; and a secret value stored for a secret is in no index term, no stored document, no result and
no log line, while the secret's name is found. `Vitals.Search` lets the API's tests read every term of an index.

**Files:**
- Modify: `src/Vitals.Search/Vitals.Search.csproj`
- Test: `tests/Vitals.Api.Tests/SearchServerTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/SearchServerTests.cs`:

~~~~csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vitals.Api.Auth;
using Vitals.Api.Search;
using Vitals.Api.Tests.Support;
using Vitals.Search.Index;

namespace Vitals.Api.Tests;

/// <summary>
/// Search on real servers (sub-project 4 spec 4, 5 and 6): two servers on one database answer the same, a rebuild asked
/// on one is done by every one, a damaged index is rebuilt when VITALS starts, and a secret value never reaches the
/// index or a result.
/// </summary>
public class SearchServerTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string SecretValue = "S3cretValue-Never-Indexed-7731";

    private static readonly string[] Queries = ["harbor", "payroll", "sftp timeout", "KB-0001", "hrapp01.riverton.example", "\"export fails\"", "payrol -harbor"];

    private static async Task CatchUpAsync(params WebApplicationFactory<Program>[] hosts)
    {
        foreach (var host in hosts)
        {
            await host.Services.GetRequiredService<SearchIndexer>().RunOnceAsync();
        }
    }

    /// <summary>Harbor HR with a server, its payroll export feed with a stored secret value, and KB-0001 on the feed.</summary>
    private static async Task<ApiSession> EstateAsync(WebApplicationFactory<Program> host)
    {
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var harbor = RecordApi.NewSystem(templates.System, "Harbor HR");
        harbor["values"] = JsonNode.Parse("""{ "environments": [ { "host": "hrapp01.riverton.example", "ips": ["10.20.30.41"], "environment": "Production" } ] }""");
        var system = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", harbor)).JsonAsync();
        var sftp = Guid.CreateVersion7();
        var feed = new JsonObject
        {
            ["name"] = "Payroll export feed",
            ["templateId"] = templates.Component,
            ["values"] = new JsonObject { ["secrets"] = new JsonArray(new JsonObject { ["id"] = sftp, ["name"] = "svc_harbor_sftp", ["location"] = "kv/apps/harbor/sftp" }) },
            ["extraFields"] = new JsonArray(new JsonObject { ["key"] = "secrets", ["section"] = "job", ["label"] = "Secrets", ["type"] = "list", ["settings"] = new JsonObject { ["itemType"] = "secret" } }),
        };
        var component = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", feed)).JsonAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await editor.Client.PutAsJsonAsync($"/api/v1/records/{component.Id()}/secrets/secrets/{sftp}", new { value = SecretValue })).StatusCode);
        Assert.True((await editor.Client.PostAsJsonAsync($"/api/v1/records/{component.Id()}/knowledge-entries", new { title = "Payroll export fails with SFTP timeout", solution = "<p>Restore the firewall rule.</p>" })).IsSuccessStatusCode);
        return await ApiSession.WithRoleAsync(host, Roles.Reader);
    }

    /// <summary>What a search answers that must be the same on every server: the total, the hits (as a set: equal scores may tie differently), the counts.</summary>
    private static async Task<string> AnswerAsync(ApiSession reader, string query)
    {
        var response = (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/search?q={Uri.EscapeDataString(query)}&pageSize=100"))!;
        var hits = response["hits"]!.AsArray().Select(h => $"{h!["id"]} {h["reason"]} {h["snippet"]}").Order(StringComparer.Ordinal);
        return $"{response["total"]} | {string.Join(" | ", hits)} | {response["counts"]!.ToJsonString()}";
    }

    [Fact]
    public async Task Two_servers_on_one_database_give_the_same_answers()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        try
        {
            await using var first = factory.With(database);
            await using var second = factory.With(database);
            var onFirst = await EstateAsync(first);
            var onSecond = await ApiSession.WithRoleAsync(second, Roles.Reader);
            await CatchUpAsync(first, second);

            foreach (var query in Queries)
            {
                Assert.Equal(await AnswerAsync(onFirst, query), await AnswerAsync(onSecond, query));
            }

            Assert.Equal(
                (await onFirst.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrapp"))!.ToJsonString(),
                (await onSecond.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrapp"))!.ToJsonString());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_rebuild_asked_for_on_one_server_is_done_by_every_server()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        try
        {
            await using var first = factory.With(database);
            await using var second = factory.With(database);
            var reader = await EstateAsync(first);
            await CatchUpAsync(first, second);
            var before = await AnswerAsync(reader, "payroll");
            var admin = await ApiSession.AdminAsync(second);

            Assert.Equal(HttpStatusCode.Accepted, (await admin.Client.PostAsync("/api/v1/search/rebuild", null)).StatusCode);
            await CatchUpAsync(first, second);

            Assert.All(new[] { first, second }, host => Assert.Equal(1, host.Services.GetRequiredService<ISearchIndex>().State!.Generation));
            Assert.Equal(before, await AnswerAsync(reader, "payroll"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_damaged_index_is_rebuilt_when_vitals_starts_and_finds_everything_again()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var settings = new (string, string?)[]
        {
            ("ConnectionStrings:Vitals", $"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False"),
            ("Search:IndexPath", Path.Combine(folder, "search")),
        };
        try
        {
            var answers = new List<string>();
            await using (var before = factory.With(settings))
            {
                var reader = await EstateAsync(before);
                await CatchUpAsync(before);
                foreach (var query in Queries)
                {
                    answers.Add(await AnswerAsync(reader, query));
                }
            }

            foreach (var file in Directory.GetFiles(Path.Combine(folder, "search", SearchIndex.LuceneFolder)))
            {
                File.WriteAllBytes(file, [0xDE, 0xAD, 0xBE, 0xEF]);
            }

            await using var after = factory.With(settings);
            var again = await ApiSession.WithRoleAsync(after, Roles.Reader);
            await CatchUpAsync(after);

            Assert.Equal(answers, await Task.WhenAll(Queries.Select(q => AnswerAsync(again, q))));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_secret_value_is_in_no_index_field_and_no_result()
    {
        var logs = new LogCollector();
        await using var host = factory.With().WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(logs)));
        var reader = await EstateAsync(host);
        await CatchUpAsync(host);
        var index = host.Services.GetRequiredService<SearchIndex>();

        var words = new[] { SecretValue, "S3cretValue", "7731", "Never-Indexed" };
        foreach (var word in words)
        {
            Assert.Equal(0, (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/search?q={Uri.EscapeDataString(word)}&archived=true"))!["total"]!.GetValue<int>());
            Assert.Empty((await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/search/quick?q={Uri.EscapeDataString(word)}"))!["records"]!.AsArray());
        }

        Assert.DoesNotContain(index.Terms(), term => term.Contains("s3cretvalue", StringComparison.OrdinalIgnoreCase) || term.EndsWith(":7731", StringComparison.Ordinal));
        Assert.DoesNotContain(SecretValue, JsonSerializer.Serialize(index.Documents()), StringComparison.Ordinal);
        Assert.Contains(index.Documents(), d => d.Title == "svc_harbor_sftp");
        Assert.DoesNotContain(logs.Entries, e => e.Message.Contains(SecretValue, StringComparison.Ordinal));
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS1061: 'SearchIndex' does not contain a definition for 'Terms' and no accessible extension method 'Terms' accepting a first argument of type 'SearchIndex' could be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The index's terms, for the API's tests**

In `src/Vitals.Search/Vitals.Search.csproj`, replace:

~~~~xml
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Search.Tests" />
  </ItemGroup>
</Project>
~~~~

with:

~~~~xml
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Search.Tests" />
    <!-- The secret-value test reads every term of a server's index. -->
    <InternalsVisibleTo Include="Vitals.Api.Tests" />
  </ItemGroup>
</Project>
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   810, Skipped:     0, Total:   810
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Search/Vitals.Search.csproj
git add tests/Vitals.Api.Tests/SearchServerTests.cs
git commit -q -F - <<'EOF'
test(api): search on real servers: two servers answer alike, a rebuild reaches every server, a damaged index is rebuilt, a secret value is never indexed

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 6: The README and the design log

The README gets search (what is searched and how to search from a script), its settings and the index folder in the
deployment notes; the design log gets 4a's decisions (48 to 64) and what was accepted for now.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: The README and the design log**

In `README.md`, replace:

~~~~markdown
curl -s -b jar "$B/records/lookup?q=hrsql" | jq '.[] | {name, match, host: .host.name, source: .host.source}'
```

## Exports

Everyone who can read a system or component can export it, as one stand-alone HTML file, as a PDF, as a Word document (`.docx`), as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top (and a PDF on every page). A secret's value is never exported: a secret says only whether a value is stored in VITALS.
~~~~

with:

~~~~markdown
curl -s -b jar "$B/records/lookup?q=hrsql" | jq '.[] | {name, match, host: .host.name, source: .host.source}'
```

## Search

`GET search` searches every system, component, field value (a list's items one by one), knowledge entry and attachment, best match first; anyone who can read can search. A query is plain words, "quoted phrases" and `-excluded` words, at most 200 characters (words past the sixteenth are left out and counted in `ignoredWords`); nothing else in it means anything, so `*`, `?`, `~`, `field:` and the like are just characters. Host names, DNS aliases, IP addresses, KB numbers (`KB-0031`, `kb31`), certificate thumbprints and external ids are matched exactly and come first; otherwise a system's name or alias counts most, then a knowledge entry's title, a component's name, short values and long text. From four letters a word also matches as the start of a word and with a typo (two from eight letters). Filters (each may repeat): `kind` (`system`, `component`, `field`, `knowledgeEntry`, `attachment`), `type`, `class`, `template` (ids), `owner`, `environment`; archived records only with `archived=true`. Each hit says where it matched (a field, a knowledge entry, a file and its page or sheet), why it ranked, and has a snippet: HTML with the text escaped and the matches in `<mark>`. The counts give the hits for every value of every filter. `GET search/quick` gives up to three systems and components, knowledge entries, hosts (names and addresses starting with a one-word query) and attachments, for the top bar. Searches have a rate limit of their own (`Api:Limits:SearchRequestsPerWindow`).

```bash
curl -s -b jar "$B/search?q=hhr" | jq '.hits[] | {title, kind, reason, snippet}'
curl -s -b jar "$B/search?q=payroll%20-sftp&class=A&kind=knowledgeEntry&kind=field&pageSize=10" | jq '{total, counts: .counts.class}'
curl -s -b jar "$B/search/quick?q=hrapp" | jq '.hosts[] | {host, record: .hit.record.name}'
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -X POST $B/search/rebuild
```

Attachments are searched by their names and the text inside: PDF, Word, Excel, PowerPoint, text, CSV, Markdown and log files are read when they are uploaded, up to 1 MB of text a file and 15 seconds; pictures are not (there is no OCR), nor are archives, Visio drawings or older Office files. A file that can't be read is kept, and found by its name. Files uploaded before search existed are read once in the background when VITALS starts.

Each server keeps its own index (`Search:IndexPath`) and brings it up to date from the database every second, so several servers behind a load balancer converge within seconds; a search answers from the server's own index, and says `rebuilding: true` while that index is being rebuilt (its results may then be incomplete). An administrator's `POST search/rebuild` makes every server rebuild its index from the database.

## Exports

Everyone who can read a system or component can export it, as one stand-alone HTML file, as a PDF, as a Word document (`.docx`), as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top (and a PDF on every page). A secret's value is never exported: a secret says only whether a value is stored in VITALS.
~~~~

In `README.md`, replace:

~~~~markdown
| `Api:PublishReference` | `Administrators` (Development: `Everyone`) | Who can see `/scalar` and `/openapi/v1.json`. |
| `Api:Limits:MaxRequestBodyBytes` | `4194304` (4 MB) | The largest request body under `/api/v1`. |
| `Api:Limits:UnsafeRequestsPerWindow`, `Api:Limits:WindowSeconds` | `120` per `60` | POST, PUT and DELETE requests allowed per user (or per address when signed out) in each window. |
| `Secrets:Keys:{keyId}` | Development: created in user-secrets on the first run | A 32-byte key, base64-encoded, that secret values are encrypted with (AES-256-GCM). Required outside Development: without one the API does not start. A key id is up to 64 letters, digits, dots, dashes and underscores. |
| `Secrets:ActiveKeyId` | Development: created with the key | The key new values are encrypted with. Values written with other configured keys stay readable. |
| `Storage:AttachmentsPath` | `App_Data/attachments` | The folder attachments are stored in, under generated names. A relative path is relative to the API project folder. |
~~~~

with:

~~~~markdown
| `Api:PublishReference` | `Administrators` (Development: `Everyone`) | Who can see `/scalar` and `/openapi/v1.json`. |
| `Api:Limits:MaxRequestBodyBytes` | `4194304` (4 MB) | The largest request body under `/api/v1`. |
| `Api:Limits:UnsafeRequestsPerWindow`, `Api:Limits:WindowSeconds` | `120` per `60` | POST, PUT and DELETE requests allowed per user (or per address when signed out) in each window. |
| `Api:Limits:SearchRequestsPerWindow` | `300` | Searches (`GET search` and `GET search/quick`) allowed per user in each window, counted apart from changes. |
| `Search:IndexPath` | `App_Data/search` | This server's search index (in its `lucene` folder, the only thing VITALS deletes there). A folder of this server's own, on its own disk; startup stops when it holds VITALS itself, is inside the folder VITALS serves its pages from, or can't be written. A relative path is relative to the API project folder. |
| `Search:PollSeconds` | `1` | How often each server reads the database's change feed into its index (0.1 to 60). |
| `Search:BatchSize`, `Search:RebuildBatchSize` | `500`, `25` | Changes applied at a time, and systems read at a time while rebuilding. |
| `Secrets:Keys:{keyId}` | Development: created in user-secrets on the first run | A 32-byte key, base64-encoded, that secret values are encrypted with (AES-256-GCM). Required outside Development: without one the API does not start. A key id is up to 64 letters, digits, dots, dashes and underscores. |
| `Secrets:ActiveKeyId` | Development: created with the key | The key new values are encrypted with. Values written with other configured keys stay readable. |
| `Storage:AttachmentsPath` | `App_Data/attachments` | The folder attachments are stored in, under generated names. A relative path is relative to the API project folder. |
~~~~

In `README.md`, replace:

~~~~markdown
- Set the secret key as environment variables or in a secret store, never in a file in the repository. Make a key with `openssl rand -base64 32`, then set `Secrets__ActiveKeyId=k1` and `Secrets__Keys__k1=<the key>`. Back the key up with the database backups: secret values cannot be read without it.
- Set `Storage:AttachmentsPath` to an absolute folder outside the application folder, so a redeployment that replaces the application folder cannot delete the attachments, and outside any folder a web server publishes. The API creates the folder if needed and does not start when it cannot write there. Back it up with the database: the database holds each file's name and hash, the folder holds its content. Watch its free space: nothing limits how much the editors upload in total.
- Set `Storage:BulkExportsPath` to an absolute folder of its own outside the application folder, with room for a bulk export of every system (one with less than 256 MB free fails at once). Bulk exports are kept in memory by the one instance VITALS runs as and run one at a time: a restart forgets them, waiting ones too (a finished file is then swept a day later), and a second instance would not see the first one's. At most 20 wait at once; more are refused until the line moves. A bulk export's file is removed once a download of it has been sent in full; a proxy that buffers responses can make a failed download look sent, so start another if that happens.
- Behind IIS, raise the request filtering limit (`maxAllowedContentLength` in `web.config`, 30 MB by default) to at least `Storage:MaxAttachmentBytes` plus 64 KB, or larger uploads are refused before they reach VITALS.
- The framework buffers an upload larger than 64 KB in a temporary file (in `ASPNETCORE_TEMP` if set, otherwise the system temporary folder) until the request ends, and VITALS then stores it, so each upload briefly needs about twice its size in free space. On Linux, point `ASPNETCORE_TEMP` at a folder on a disk, not on a RAM-backed `tmpfs` (`/tmp` often is one), or large uploads use memory. Watch the free space of both folders: there is no total quota.
- To rotate the key, add a new one (`Secrets__Keys__k2`) and make it the active one (`Secrets__ActiveKeyId=k2`). New values use the new key; values stored before stay readable while the old key is configured, and the API warns at startup about stored values whose key is missing. Re-encrypting old values with the new key is not available yet, so keep old keys. Revealing a value whose key is no longer configured (or whose stored bytes were changed) answers 409; the reason is in the API's log. Key ids ignore case: `K1` and `k1` are the same key.
~~~~

with:

~~~~markdown
- Set the secret key as environment variables or in a secret store, never in a file in the repository. Make a key with `openssl rand -base64 32`, then set `Secrets__ActiveKeyId=k1` and `Secrets__Keys__k1=<the key>`. Back the key up with the database backups: secret values cannot be read without it.
- Set `Storage:AttachmentsPath` to an absolute folder outside the application folder, so a redeployment that replaces the application folder cannot delete the attachments, and outside any folder a web server publishes. The API creates the folder if needed and does not start when it cannot write there. Back it up with the database: the database holds each file's name and hash, the folder holds its content. Watch its free space: nothing limits how much the editors upload in total.
- Set `Storage:BulkExportsPath` to an absolute folder of its own outside the application folder, with room for a bulk export of every system (one with less than 256 MB free fails at once). Bulk exports are kept in memory by the one instance VITALS runs as and run one at a time: a restart forgets them, waiting ones too (a finished file is then swept a day later), and a second instance would not see the first one's. At most 20 wait at once; more are refused until the line moves. A bulk export's file is removed once a download of it has been sent in full; a proxy that buffers responses can make a failed download look sent, so start another if that happens.
- Set `Search:IndexPath` on each server to an absolute folder of its own on that server's local disk (not a network share: Lucene's locking and file handling need a local file system), outside the application folder and outside any folder a web server publishes (the index holds the text of every record and attachment). The API creates it readable by its own account only (where the system has such permissions; on Windows set the folder's permissions), and the index's files follow the account's default permissions (`umask`), so run VITALS under an account of its own. The index is made from the database: there is no need to back it up, and deleting it (with VITALS stopped) makes the server rebuild it. Search is ready for several servers; the bulk export queue, the data-protection keys, the attachments folder and the rate limits are still each server's own (a separate deployment task).
- The change feed (`SearchChanges`) keeps a week of changes; a server whose index is further behind than that rebuilds it when it starts.
- Behind IIS, raise the request filtering limit (`maxAllowedContentLength` in `web.config`, 30 MB by default) to at least `Storage:MaxAttachmentBytes` plus 64 KB, or larger uploads are refused before they reach VITALS.
- The framework buffers an upload larger than 64 KB in a temporary file (in `ASPNETCORE_TEMP` if set, otherwise the system temporary folder) until the request ends, and VITALS then stores it, so each upload briefly needs about twice its size in free space. On Linux, point `ASPNETCORE_TEMP` at a folder on a disk, not on a RAM-backed `tmpfs` (`/tmp` often is one), or large uploads use memory. Watch the free space of both folders: there is no total quota.
- To rotate the key, add a new one (`Secrets__Keys__k2`) and make it the active one (`Secrets__ActiveKeyId=k2`). New values use the new key; values stored before stay readable while the old key is configured, and the API warns at startup about stored values whose key is missing. Re-encrypting old values with the new key is not available yet, so keep old keys. Revealing a value whose key is no longer configured (or whose stored bytes were changed) answers 409; the reason is in the API's log. Key ids ignore case: `K1` and `k1` are the same key.
~~~~

In `README.md`, replace:

~~~~markdown
| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation, and the export document every format renders. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments and the audit log). |
| `src/Vitals.Export` | The export renderers (HTML, PDF with PDFsharp and MigraDoc, Word with the Open XML SDK, Markdown, JSON) and the on-call summary's, the JSON export's schema, and the fonts HTML and PDF exports embed (SIL Open Font License, licences beside them). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery, the HTTP endpoints, and the published Angular client. |
~~~~

with:

~~~~markdown
| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation, and the export document every format renders. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments, the audit log and search's change feed and documents). |
| `src/Vitals.Search` | Search: attachments' text (PDF with PdfPig, Word, Excel and PowerPoint with the Open XML SDK) and the Lucene.NET index, its query, ranking and snippets. |
| `src/Vitals.Export` | The export renderers (HTML, PDF with PDFsharp and MigraDoc, Word with the Open XML SDK, Markdown, JSON) and the on-call summary's, the JSON export's schema, and the fonts HTML and PDF exports embed (SIL Open Font License, licences beside them). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery, the HTTP endpoints, and the published Angular client. |
~~~~

In `docs/design-log.md`, replace:

~~~~markdown
- A waiting or running bulk export can't be cancelled; its owner waits for it (or its failure) before asking for another.
- An export still lists every record's attachments (to name images it leaves out) even though a bulk export never includes them: more queries for a large bulk export, not more data.
- The selection lives on the Systems list while it is open; leaving the page forgets it.
~~~~

with:

~~~~markdown
- A waiting or running bulk export can't be cancelled; its owner waits for it (or its failure) before asking for another.
- An export still lists every record's attachments (to name images it leaves out) even though a bulk export never includes them: more queries for a large bulk export, not more data.
- The selection lives on the Systems list while it is open; leaving the page forgets it.

## 2026-10-07: Sub-project 4a (search: the index and the API)

**Lucene.NET 4.8.0-beta00018, Analysis.Common and Highlighter, pinned.** They bring Lucene.Net.Memory and Lucene.Net.Queries (the same version) and J2N 2.1.0; all are Apache-2.0 (Lucene.NET's licence file also carries the notices of code it includes: Unicode data, BSD, MIT, and one helper class under the Microsoft Limited Public License). Lucene.Net.QueryParser and Lucene.Net.Facet are not used. PdfPig 0.1.16 and the Open XML SDK 3.5.1, pinned before, now ship in `Vitals.Search`. *Why:* spec 4 sections 2 and 8; queries are built from analyzed words, and counts come from doc values.

**Attachments' text is read at upload, within caps, and saved with the file.** A row a page (a PDF page, a Word page as Word last laid it out, an Excel sheet with its name, a slide; a text, CSV, Markdown or log file is one page) in `AttachmentText`, or one row with the reason. Caps: 1 MB of text, 15 seconds (what was read is kept; a reader still going 5 seconds later is abandoned), files over 64 MB not read, 64 MB unpacked in all (Flate, LZW and run-length streams in PDFs are sized before they are unpacked; Office packages are checked before the Open XML SDK opens them and read as streams, a chunk of text at a time), two files at a time (a file that waits more than 20 seconds for a turn is left Busy, and read when VITALS next starts). Reading never fails an upload; a file that can't be read is found by its name. *Why:* spec 4 sections 2 and 3; the review measured a 770 KB PDF using 3.4 GB and a 250 MB text node 1.5 GB before these caps.

**A one-off pass reads the files uploaded before search, claiming each first.** It runs in the background at every start, reads the files without text and those left Busy, and finds nothing to do once every file has text. Each file is claimed with a committed "Reading it didn't finish" row, replaced by its text; stopping VITALS mid-file gives the claim back. *Why:* spec 4 section 3; a second server leaves a claimed file alone, and a file that stops VITALS isn't read at every start.

**Every change search shows writes a change feed row in the same save.** A SaveChanges interceptor on every context, as the audit's: systems and components (created, deleted, or changed in what search reads: archive, restore, move and template upgrade included; a review writes none), knowledge entries, uploads and deletes, and attachments' text. A save tried again drops the rows it had added. *Why:* spec 4 section 4; nothing can change without the feed knowing.

**The feed's numbers are the database's, read with gaps.** An identity (SQL Server) or AUTOINCREMENT (SQLite) number; each server's cursor keeps the last number applied and the numbers below it not seen yet, reads those again each poll, and gives one up after 10 minutes (past 200 gaps the closest are joined). Applying a row indexes its system again from the database as it is now, so late or repeated rows do no harm. After a rebuild the missing numbers among the newest 1,000 are gaps. *Why:* spec 4 section 8; transactions commit in their own order and SQL Server's identity skips, and a counter locked by every save would make every save wait for every other.

**The feed keeps a week.** Each server trims rows older than a week once an hour, 1,000 at a time, after raising the `Search:TrimmedThrough` counter; a server whose index applied less rebuilds (checked again after each read, in case another server trimmed meanwhile). The feed's highest number is its newest row's or the trimmed-through number. *Why:* spec 4 section 4; without the highest number a feed trimmed empty made every poll rebuild.

**Each server has its own index, with its state committed inside it.** `Search:IndexPath` (default `App_Data/search`), the index in its `lucene` folder (the only thing deleted there), created for VITALS' own account, never in the web root or around VITALS itself. The format version, the rebuild generation and the feed cursor are the index's own commit data (in Lucene's `segments_N`, beside its other files) rather than a separate file, so they can never disagree with it. An index that can't be read is made again; one another process holds is retried with back-off, and searches meanwhile say it is being rebuilt. *Why:* spec 4 sections 4 and 8.

**The indexer.** Every second it applies up to 500 rows, indexing each system touched again whole (a system's name and class are in its components', entries' and files' documents), 25 systems at a time; it rebuilds when the index has no finished build, another format, an older generation than `Search:RebuildGeneration`, is further behind than the feed keeps, or ahead of the database. A rebuild empties the index and commits it unfinished first, so a server stopped halfway rebuilds again; searches answer meanwhile from what is there. Hourly it merges away replaced documents. A record whose values can't be read is indexed by its name, logged, and never stops the rest. *Why:* spec 4 sections 4 and 5.

**What a document holds.** One for each system and component, field value (a list's items one by one), knowledge entry, attachment name and attachment page; each carries its record's name, system and parent, its system's type and class (the guide's "system type" and class filters, so a component and everything on it go with its system), its own template, owner and environments (its own servers'), and whether it is archived, codes in lower case. Words come from each field type's `GetSearchText` and exact terms from `GetIndexTerms` (plus thumbprints and KB numbers); field labels aren't searched; secret values are never read. *Why:* spec 4 section 3; a list's items are what people look for ("svc_harbor_sftp").

**The query is words, phrases and exclusions, and nothing else.** At most 200 characters (a 400 otherwise); words past the sixteenth left out and counted. No Lucene syntax is ever parsed: the query is built from the analyzer's words (runs of letters and digits, lower case, accents folded, no stemming). *Why:* spec 4 sections 2 and 5.

**Ranking.** BM25 with the spec 1 boosts in five fields; from four letters a word also matches as a prefix (half its weight) and with a typo, two from eight letters (0.4), each expanding to 50 terms at most; exact terms (hosts, DNS aliases, addresses, KB numbers, thumbprints, external ids) score 10,000, so they come first; one or two words need one to match, three or more at least half; phrases must match and exclusions mustn't. A field's average length is taken over the documents that have it. Equal scores are ordered by id. *Why:* spec 4 section 3; with Lucene 4.8's average over every document a knowledge entry's title counted as fourteen times too long and lost to a short field value.

**Results.** Each hit: kind, title, its record, where it matched, a snippet (the best 180 characters of the first part with a match, every character escaped before matches are marked with `<mark>`; prefixes and typos expanded once a request, never against a hit's own text), the reason ("Name", "Alias", "Host name", "KB title", "In Servers", "In runbook.pdf, page 3"), whether an exact term matched, and a strength from 1 to 4. Counts: each filter's values over the hits that pass every other filter; kinds, types, classes and environments with every value, templates in use, owners with hits (ignoring case), active and archived. Up to 100 a page and the first 1,000 results; filters of at most 50 values. *Why:* spec 4 sections 3 and 5; the review found that highlighting a 4-letter prefix in a long page could exceed Lucene's 1,024 clauses (a 500) and that reading whole 1 MB pages for snippets cost seconds.

**Quick results, the endpoints and their limit.** `GET search/quick` gives up to three systems and components, entries and attachments, and for one word up to three hosts by their start. `GET search` and `GET search/quick` are for every reader; `POST search/rebuild` for Administrators (202 with the new generation, audited as a setting). Searches have a rate limit apart from changes, `Api:Limits:SearchRequestsPerWindow` (300 a minute a person). *Why:* spec 4 sections 3 and 5; quick results ask as a person types.

**The 50 ms budget is the index's.** A test indexes 500 systems with 5,000 knowledge entries (11,000 documents) on disk and checks that each of eleven typical queries answers within 50 ms at the median, searches and quick results (a few milliseconds on the development machine), and that the worst query a reader can send answers within a second. *Why:* spec 4 section 4; building that estate through the database would take minutes.

**An independent review read the plans and code as they were written.** Its findings are folded in: the PDF and Office memory caps, two extractions at a time, the pass's claims, joined gaps, parameterised gap reads, trimming in batches and checked after reading, the feed's highest number, the highlighter's single expansion and the shorter stored text, a bad record never stopping indexing, retrying an index another process holds, merging away replaced documents, owners counted ignoring case. *Why:* the brief's security lens (hostile files, the feed's correctness, query injection, snippet escaping, secret values).

**Accepted for now (4a):**
- Out-of-order commits on SQL Server are tested by simulation on SQLite (no SQL Server where VITALS is built); the cursor assumes no save's transaction lasts 10 minutes.
- Two servers rank the same hits a little differently until replaced documents are merged away (hourly): Lucene counts them in its statistics. They find the same hits.
- A match past a long page's first 50,000 characters is found, but its snippet shows the page's start.
- A reader abandoned at the time limit keeps using the processor until it ends (within the caps), holding one of the two turns; a file that waits more than 20 seconds for a turn is searchable by name until VITALS next starts.
- Every server runs the one-off pass's first query at each start (the claims keep a file from being read twice).
- Pictures in PDFs (DCT, JPX, JBIG2, CCITT) are counted after they are decoded; reading text doesn't decode them.
- Word pages follow where Word last laid the document out; a document saved by another program is one page.
- Locking between two processes is tested within one process; the README asks for the index on local disk.
- The index's files follow the server account's default permissions (the folder is created for VITALS' account only).
- There is no sort but best match, and a host name in a snippet has each of its words marked.
- Owners are counted under the first spelling met.
- Each server trims the feed hourly without coordinating with the others; the batches keep that cheap.
~~~~

- [ ] **Step 2: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: README and design log for 4a: search, its settings and the index folder; 4a's decisions

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Sub-project 4a exit criteria

Run, with ports 5180 and 4200 free:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   810, Skipped:     0, Total:   810
      Tests  665 passed (665)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  79 passed
~~~~

- `dotnet build` reports 0 warnings; the five .NET test projects pass with the counts above; the client's unit tests, lint, `check:api` and the build checks pass; Playwright passes every test (no screen changed in 4a).
- A search for an alias, a typo, a host name, an IP address, a KB number and attachment text finds what the guide expects, first; filters and their counts, paging, quick results and rebuilding work through the API; two servers on one database answer the same; a secret value is never indexed; a typical query answers within 50 ms.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plans' code was reviewed while they were written (Decision 64).
- [ ] `docs/design-log.md` has the 4a section (Task 6) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** `feature/4a-search` from main `36af015` (after the 4a specs and samples merged), the code base the plans expected; plans 4a-1 and 4a-2 are one pull request.
- **Final counts:** Search 99, Export 191, Core 565, Data 707, Api 810, with 0 warnings. The client has 665 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 79 tests. `dotnet build` and `dotnet test` pass without Node.js.
- **Divergences:** none. Every block was applied verbatim, and every fails-first step failed as written. Commit trailers name the model that wrote each commit.
- **Reviews:** none beyond the review while the plans were written, as Michael chose on 2026-10-05.

## Next: 4b (the screens)

Sub-project 4b is the Search page and the top bar's quick results (spec 4 section 3 "4b"), from the samples in
`docs/design-samples/sub-project-4/`, once Michael has approved them.

- **For 4b:**
  - `GET search` takes `q`, repeated `kind`, `type`, `class`, `template`, `owner` and `environment`, `archived`, `page` and `pageSize` (1 to 100; at most the first 1,000 results); its counts list every value of each filter with a label, so the filters can be drawn from them. A hit's `snippet` is HTML that holds only `<mark>` elements, its text escaped; the Search page can bind it as HTML through Angular's sanitizer or build it from text and marks. `strength` (1 to 4) is for the sample's meter; `reason` is its words.
  - `GET search/quick` gives up to three of each group; a host comes with the host it matched.
  - `rebuilding` says the server's index is being rebuilt ("Search is being rebuilt; results may be incomplete").
  - Searches have their own rate limit (300 a minute a person): the quick results should wait for typing to pause (spec 4: after 2 characters, with a short delay) and drop answers to older queries.
  - Sort orders other than best match (the sample's "Newest", "System name") aren't in the API.
- **For Michael:**
  - Lucene.NET's licence file adds, to the Apache License, the notice of one helper class under the Microsoft Limited Public License, limited to Microsoft run-time technology such as .NET (Decision 48). Spec 4 asks for MIT or Apache-2.0 packages: is that acceptable?
  - The approved sample's Search page has a "Sort" (Best match, Newest, System name); spec 4 and this API sort by best match only. Leave sorting out of 4b's samples, or add it in 4b?
  - The type and class filters follow a hit's system (a component and its entries and files go with their system); template, owner and environment are the record's own (Decision 56).
  - Beyond the spec: `Api:Limits:SearchRequestsPerWindow` (300 searches a minute a person), `strength` and `ignoredWords` in the response, external ids matched exactly too, and the 50 ms test in the index's tests rather than the API's (Decisions 59, 60, 62 and 63).
  - The last applied sequence lives in the index's own commit data, beside its files, rather than in a file of its own (Decision 54).
  - A file VITALS was too busy to read when it was uploaded (two hostile or huge files being read for 20 seconds) is searchable by name until VITALS next starts; 4b could say so on the record's attachments.
  - What the design log records as accepted for now (Decision 64).
