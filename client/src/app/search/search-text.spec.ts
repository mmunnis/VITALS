import { closeSpellings, fold, markRuns, markText, onlyClose, parseQuery, queryTokens, snippetRuns, tokens } from './search-text';

describe('search text', () => {
  describe('parseQuery', () => {
    it('takes a query apart as the API does: words, "phrases" and -exclusions', () => {
      expect(parseQuery('  payroll "session  expired" -sftp -"bank file" "unclosed quote')).toEqual({
        words: ['payroll'],
        phrases: ['session expired', 'unclosed quote'],
        excluded: ['sftp', 'bank file'],
      });
    });

    it('treats every other character as part of a word, and counts a repeated word once', () => {
      expect(parseQuery('host:hrsql* OR (a~) Payroll payroll - x-y')).toEqual({ words: ['host:hrsql*', 'OR', '(a~)', 'Payroll', 'x-y'], phrases: [], excluded: [] });
    });

    it('uses the first 16 words and phrases, as the API does', () => {
      const parsed = parseQuery(Array.from({ length: 20 }, (_, i) => `w${i}`).join(' '));

      expect(parsed.words).toHaveLength(16);
      expect(parsed.words.at(-1)).toBe('w15');
    });

    it('reads at most 200 characters', () => {
      expect(parseQuery('a'.repeat(250)).words[0]).toHaveLength(200);
    });
  });

  it('folds and splits words as the index reads them', () => {
    expect(fold('Café ÉCLAIR')).toBe('cafe eclair');
    expect(tokens('hrsql-p01.corp, Café!')).toEqual(['hrsql', 'p01', 'corp', 'cafe']);
    expect(queryTokens('Harb "Session expired" -sftp')).toEqual(['harb', 'session', 'expired']);
  });

  describe('snippetRuns', () => {
    it('reads the marks and the five escapes, and nothing else', () => {
      expect(snippetRuns('Tom &amp; Jerry &lt;b&gt; <mark>pay&#39;s</mark> &quot;x&quot; &copy;')).toEqual([
        { text: 'Tom & Jerry <b> ', mark: false },
        { text: "pay's", mark: true },
        { text: ' "x" &copy;', mark: false },
      ]);
    });

    it('keeps any other tag as text, so no snippet can become markup', () => {
      const runs = snippetRuns('<img src=x onerror=alert(1)><mark>a</mark></mark><mark><mark>b</mark><script>c</script>');

      expect(runs).toEqual([
        { text: '<img src=x onerror=alert(1)>', mark: false },
        { text: 'a', mark: true },
        { text: '</mark>', mark: false },
        { text: '<mark>b', mark: true },
        { text: '<script>c</script>', mark: false },
      ]);
    });
  });

  describe('markRuns', () => {
    it('cuts a mark to the start of the word that was typed', () => {
      expect(markRuns('from the ERP into <mark>Harbor</mark> HR', 'harb')).toEqual([
        { text: 'from the ERP into ', mark: false, close: false },
        { text: 'Harb', mark: true, close: false },
        { text: 'or', mark: false, close: false },
        { text: ' HR', mark: false, close: false },
      ]);
    });

    it('says a mark is a close spelling when no typed word starts it', () => {
      const runs = markRuns('<mark>Harbor</mark> HR', 'harbr');

      expect(runs).toEqual([
        { text: 'Harbor', mark: true, close: true },
        { text: ' HR', mark: false, close: false },
      ]);
      expect(onlyClose(runs)).toBe(true);
      expect(closeSpellings(runs)).toEqual(['harbor']);
    });

    it('joins the marks of a host name and of a phrase when the query has them together', () => {
      expect(markRuns('<mark>hrsql</mark>-<mark>p01</mark>.corp.riverton.example', 'hrsql-p01').slice(0, 2)).toEqual([
        { text: 'hrsql-p01', mark: true, close: false },
        { text: '.corp.riverton.example', mark: false, close: false },
      ]);
      expect(markRuns('“<mark>Session</mark> <mark>expired</mark>”', '"session expired"')[1]).toEqual({ text: 'Session expired', mark: true, close: false });
      expect(markRuns('<mark>hrsql</mark>-<mark>p01</mark>', 'hrsql p01')).toHaveLength(3);
    });
  });

  describe('markText', () => {
    it('marks the start of a typed word in a title, and the close spellings a snippet marked', () => {
      expect(markText('Harbor HR', 'harb')).toEqual([
        { text: 'Harb', mark: true, close: false },
        { text: 'or HR', mark: false, close: false },
      ]);
      expect(markText('Harbor HR', 'harbr', markRuns('<mark>Harbor</mark>', 'harbr'))).toEqual([
        { text: 'Harbor', mark: true, close: true },
        { text: ' HR', mark: false, close: false },
      ]);
      expect(markText('Nothing here', 'payroll')).toEqual([{ text: 'Nothing here', mark: false, close: false }]);
    });
  });

  it('says a hit with no marks, or one typed mark, is not only close spellings', () => {
    expect(onlyClose([{ text: 'a', mark: false, close: false }])).toBe(false);
    expect(onlyClose([...markRuns('<mark>Harbor</mark> <mark>payroll</mark>', 'harbr payroll')])).toBe(false);
  });
});
