import type { LookupValue } from '../api/types';
import {
  CHANGES,
  ITEMS,
  RECORDS,
  cycleText,
  expiringView,
  gapView,
  gaps,
  longDay,
  pageItems,
  pageSub,
  position,
  recentView,
  recordLink,
  reviewView,
} from './dashboard-view';
import { NOW, erp, expiring, feed, harbor, keystone, permit, reviewItem } from './testing';

const lookup = (code: string, reviewCycleDays: number | null, isActive = true): LookupValue => ({ code, label: code, sortOrder: 10, isActive, reviewCycleDays, inverseLabel: null });

describe('dashboard view', () => {
  it('says the day and what the panels cover', () => {
    expect(longDay('2026-10-03')).toBe('Saturday, October 3, 2026');
    expect(pageSub(12, false, false)).toBe('What needs attention across 12 systems, most urgent first.');
    expect(pageSub(1, false, false)).toBe('What needs attention across 1 system, most urgent first.');
    expect(pageSub(2, true, false)).toBe('What needs attention on the 2 systems you own or support, most urgent first.');
    expect(pageSub(12, false, true)).toBe('Nothing needs attention right now.');
  });

  it('says the review cycles as the sample does, grouping classes with the same cycle', () => {
    expect(cycleText([lookup('A', 90), lookup('B', 180), lookup('C', 365), lookup('D', 365), lookup('X', null), lookup('Z', 30, false)])).toBe(
      'Review cycle by class: A 90 days · B 180 · C and D 365',
    );
    expect(cycleText([])).toBe('');
  });

  it('counts a panel’s rows, with the range once there are pages', () => {
    expect(position(8, 1, 5, ITEMS)).toBe('1–5 of 8 items');
    expect(position(8, 2, 5, ITEMS)).toBe('6–8 of 8 items');
    expect(position(3, 1, 5, RECORDS)).toBe('3 records');
    expect(position(1, 1, 5, CHANGES)).toBe('1 change');
    expect(position(1234, 3, 50, ITEMS)).toBe('101–150 of 1,234 items');
  });

  it('shortens long runs of pages to the first, the last and those around this one', () => {
    expect(pageItems(1, 3)).toEqual([1, 2, 3]);
    expect(pageItems(5, 12)).toEqual([1, null, 4, 5, 6, null, 12]);
    expect(pageItems(1, 12)).toEqual([1, 2, null, 12]);
  });

  it('links a record to its own page', () => {
    expect(recordLink(harbor)).toEqual(['/systems', harbor.id]);
    expect(recordLink(feed)).toEqual(['/components', feed.id]);
  });

  it('tags an expiring item by how soon it comes, and says a past one’s age', () => {
    const certificate = expiringView(expiring({ record: harbor, name: 'harbor', daysLeft: 12 }));
    const secret = expiringView(expiring({ record: feed, kind: 'secret', name: 'svc_harbor_sftp', daysLeft: 0 }));
    const past = expiringView(expiring({ record: harbor, kind: 'secret', name: 'svc_gis_publish', daysLeft: -3 }));
    const date = expiringView(expiring({ record: harbor, kind: 'date', name: 'Renewal date', daysLeft: 59 }));

    expect(certificate).toEqual({
      tag: { key: 'Warning', days: 12, tone: 'warn', spoken: '12 days left' },
      kind: 'Certificate',
      icon: 'cert',
      plain: false,
      dateLabel: 'Expires',
      date: 'Oct 15, 2026',
      ago: null,
    });
    expect([secret.tag, secret.icon]).toEqual([{ key: 'Critical', days: 0, tone: 'crit', spoken: 'expires today' }, 'key']);
    expect([past.tag, past.dateLabel, past.ago]).toEqual([{ key: 'Expired', days: 3, tone: 'crit', spoken: 'expired 3 days ago' }, 'Expired', '3 days ago']);
    expect([date.tag.key, date.tag.tone, date.kind, date.icon, date.plain, date.dateLabel]).toEqual(['Upcoming', '', 'Watched date', 'cal', true, 'Date']);
  });

  it('tags a review by how overdue it is, or its age, and draws the age against the cycle', () => {
    const overdue = reviewView(reviewItem({ record: permit, ageDays: 212, cycleDays: 90 }));
    const young = reviewView(reviewItem({ record: harbor, ageDays: 41, cycleDays: 90 }));
    const never = reviewView(reviewItem({ record: erp, ageDays: 262, cycleDays: 365, lastReviewedAt: null }));
    const dueToday = reviewView(reviewItem({ record: harbor, ageDays: 90, cycleDays: 90 }));
    const part = reviewView(reviewItem({ record: feed, ageDays: 100, cycleDays: 90 }));

    expect(overdue).toEqual({
      tag: { key: 'Overdue', days: 122, tone: 'crit', spoken: '122 days overdue' },
      sub: '122 days overdue',
      reviewed: 'Mar 5, 2026',
      never: false,
      fill: 100,
      cycle: (90 / 212) * 100,
      over: true,
    });
    expect([young.tag, young.sub, young.fill, young.cycle, young.over]).toEqual([
      { key: 'Age', days: 41, tone: '', spoken: 'not reviewed in 41 days' },
      'Due Nov 21, 2026 · in 49 days',
      (41 / 90) * 100,
      100,
      false,
    ]);
    expect([never.reviewed, never.never, never.sub]).toEqual(['Never · added Jan 14, 2026', true, 'Due Jan 14, 2027 · in 103 days']);
    expect(dueToday.sub).toBe('Due today');
    expect(part.sub).toBe('Component of Harbor HR · 10 days overdue');
  });

  it('says what each gap is and how an editor fills it', () => {
    expect(gapView({ kind: 'required', fieldKey: 'supportContacts', label: 'Support contacts' }, erp)).toEqual({
      tag: 'Required',
      tone: 'stag--outline-crit',
      lead: '“Support contacts”',
      strong: false,
      rest: 'is empty.',
      action: 'Add support contacts',
      link: ['/systems', erp.id, 'edit'],
      fragment: null,
    });
    expect(gapView({ kind: 'required', fieldKey: 'serviceNowCi', label: 'ServiceNow CI' }, erp).action).toBe('Add ServiceNow CI');
    expect(gapView({ kind: 'required', fieldKey: 'schedule', label: 'Schedule' }, feed).link).toEqual(['/components', feed.id, 'edit']);
    expect(gapView({ kind: 'ownerEmail', fieldKey: null, label: null }, erp)).toMatchObject({ tag: 'Owner email', lead: 'No owner email,', strong: true, rest: 'so its owner gets no reminders.', action: 'Add an owner' });
    expect(gapView({ kind: 'knowledge', fieldKey: null, label: null }, keystone)).toMatchObject({
      tag: 'Knowledge',
      tone: 'stag--quiet',
      lead: 'No knowledge entries.',
      action: 'Add the first entry',
      link: ['/systems', keystone.id],
      fragment: 'sec-panel-knowledge',
    });
    expect([gaps(1), gaps(3)]).toEqual(['1 gap', '3 gaps']);
  });

  it('says when a recent change was, and a component’s under its system', () => {
    expect(recentView({ record: harbor, at: '2026-09-30T15:00:00Z', change: 'Changed Environments' }, NOW)).toEqual({
      what: 'Changed Environments',
      when: '3 days ago',
      title: 'Sep 30, 2026',
    });
    expect(recentView({ record: feed, at: NOW.toISOString(), change: 'Created' }, NOW)).toMatchObject({ what: 'Harbor HR › Created', when: 'today' });
  });
});
