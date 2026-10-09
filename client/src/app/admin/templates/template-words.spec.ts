import { NOW, at } from '../testing';
import { archivedWords, byWho, draftWords, publishedWords, records, revisionWords, versionTags } from './template-words';
import { registerItem } from './testing';

describe('template words', () => {
  it('says who published a version, and when', () => {
    expect(publishedWords(registerItem(), 'Marcus Lee', NOW)).toBe('Published Jun 12, 2026 by Sam Whitaker');
    expect(publishedWords(registerItem({ publishedBy: 'Marcus Lee', publishedAt: at(10, 3, 14, 41) }), 'Marcus Lee', NOW)).toBe('Published today at 14:41 by you');
    expect(publishedWords(registerItem({ currentVersion: 1, publishedBy: 'System', publishedAt: at(1, 14, 9, 0, 2025) }), 'Marcus Lee', NOW)).toBe('Published Jan 14, 2025, when VITALS was installed');
    expect(publishedWords(registerItem({ currentVersion: 2, publishedBy: 'System' }), 'Marcus Lee', NOW)).toBe('Published Jun 12, 2026 by VITALS');
    expect(publishedWords(registerItem({ currentVersion: 0, publishedAt: null, publishedBy: null }), 'Marcus Lee', NOW)).toBe('Not published yet');
  });

  it('says who saved a draft last, and who archived a template', () => {
    expect(draftWords({ updatedAt: at(10, 3, 14, 30), updatedBy: 'Marcus Lee' }, 'Marcus Lee', NOW)).toEqual({ by: 'you', when: 'saved today at 14:30' });
    expect(draftWords({ updatedAt: at(9, 30, 11, 0), updatedBy: 'Sam Whitaker' }, 'Marcus Lee', NOW)).toEqual({ by: 'Sam Whitaker', when: 'saved Sep 30' });
    expect(archivedWords(registerItem({ archivedAt: at(4, 2), archivedBy: 'Sam Whitaker' }), 'Marcus Lee', NOW)).toBe('Archived Apr 2, 2026 by Sam Whitaker');
    expect(byWho('System', 'Marcus Lee')).toBe('VITALS');
  });

  it('counts the records on each version, older versions marked', () => {
    expect(versionTags(registerItem())).toEqual({
      tags: [
        { version: 3, count: 5, old: false, label: '5 systems on version 3' },
        { version: 2, count: 2, old: true, label: '2 systems on version 2, an older version' },
      ],
      note: '2 on an older version',
    });
    expect(versionTags(registerItem({ appliesTo: 'component', currentVersion: 1, records: [{ version: 1, records: 3 }] })).note).toBe('All 3 on the current version');
    expect(versionTags(registerItem({ currentVersion: 1, records: [{ version: 1, records: 1 }] })).note).toBe('All on the current version');
    expect(versionTags(registerItem({ records: [] }))).toEqual({ tags: [], note: 'No records' });
    expect(versionTags(registerItem({ currentVersion: 0, records: [] }))).toEqual({ tags: [], note: 'Not offered yet. Publish version 1 first.' });
    expect(records(1, 'component')).toBe('1 component');
  });

  it('says the revision pair', () => {
    expect(revisionWords(3, 4)).toBe('Version 3, with a draft of version 4');
    expect(revisionWords(0, 1)).toBe('Not published yet, with a draft of version 1');
    expect(revisionWords(2, null)).toBe('Version 2');
  });
});
