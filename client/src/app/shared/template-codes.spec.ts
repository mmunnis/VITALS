import { SEEDED_TEMPLATES, templateCode } from './template-codes';

describe('template codes', () => {
  it('give the seeded templates their sample codes, and others their first three letters', () => {
    expect([SEEDED_TEMPLATES.vendedSystem, SEEDED_TEMPLATES.databaseServer, SEEDED_TEMPLATES.database.toUpperCase()].map((id) => templateCode(id, 'x'))).toEqual(['VND', 'DBS', 'DB']);
    expect(templateCode('t-1', 'Load balancer')).toBe('LOA');
    expect(templateCode('t-2', '42')).toBe('—');
  });
});
