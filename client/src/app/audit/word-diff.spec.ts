import { diff, diffWords, markHtml, sharesWords, tokens } from './word-diff';

describe('word-diff', () => {
  it('keeps hyphens, dots, colons and slashes inside a word', () => {
    expect(tokens('three-year 10.20.4.12 at 01:30, kv/apps/harbor.')).toEqual(['three-year', ' ', '10.20.4.12', ' ', 'at', ' ', '01:30', ',', ' ', 'kv/apps/harbor', '.']);
  });

  it('finds the shortest edit between two lists', () => {
    expect(diff(['a', 'b', 'c', 'd'], ['a', 'c', 'd', 'e'])).toEqual([
      { kind: 'same', items: ['a'] },
      { kind: 'del', items: ['b'] },
      { kind: 'same', items: ['c', 'd'] },
      { kind: 'add', items: ['e'] },
    ]);
    expect(diff([], [])).toEqual([]);
    expect(diff(['x'], [])).toEqual([{ kind: 'del', items: ['x'] }]);
  });

  it('marks a changed word, a changed time and a removed word as the samples do', () => {
    expect(diffWords('Named users, annual subscription', 'Named users, three-year subscription')).toEqual([
      { kind: 'same', text: 'Named users, ' },
      { kind: 'del', text: 'annual' },
      { kind: 'add', text: 'three-year' },
      { kind: 'same', text: ' subscription' },
    ]);
    expect(diffWords('Daily at 01:30', 'Daily at 02:15')).toEqual([
      { kind: 'same', text: 'Daily at ' },
      { kind: 'del', text: '01:30' },
      { kind: 'add', text: '02:15' },
    ]);
    expect(diffWords('these three components', 'these components')).toEqual([
      { kind: 'same', text: 'these ' },
      { kind: 'del', text: 'three ' },
      { kind: 'same', text: 'components' },
    ]);
  });

  it('joins neighbouring changes into one removal and one addition', () => {
    expect(diffWords('annual subscription renewed', 'three-year plan renewed')).toEqual([
      { kind: 'del', text: 'annual subscription' },
      { kind: 'add', text: 'three-year plan' },
      { kind: 'same', text: ' renewed' },
    ]);
  });

  it('says whether two values share a word, so unrelated ones are shown side by side unmarked', () => {
    expect(sharesWords(diffWords('Daily at 01:30', 'Daily at 02:15'))).toBe(true);
    expect(sharesWords(diffWords('Outbound', 'Inbound'))).toBe(false);
  });

  it('marks rich text inside its own structure, a new paragraph whole', () => {
    expect(markHtml('<p>Most are posted at status.example.</p>', '<p>Most are posted at status.example.</p><p>Check it before calling.</p>')).toBe(
      '<p>Most are posted at status.example.</p><p><ins>Check it before calling.</ins></p>',
    );
    expect(markHtml('<p>Most involve these three components. See status.example.</p>', '<p>Most involve these components. See status.example; check it first.</p>')).toBe(
      '<p>Most involve these <del>three </del>components. See status.example<ins>; check it first</ins>.</p>',
    );
  });

  it('keeps the new text’s tags, drops tags only the old text had, and leaves entities as they were', () => {
    expect(markHtml('<p>Use <strong>A</strong> &amp; B.</p>', '<p>Use A &amp; B.</p>')).toBe('<p>Use A &amp; B.</p>');
    expect(markHtml('<p>Use A.</p>', '<p>Use <strong>B</strong>.</p>')).toBe('<p>Use <del>A</del><strong><ins>B</ins></strong>.</p>');
  });
});
