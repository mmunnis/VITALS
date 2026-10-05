import { knowledgeNumber, padNumber } from './knowledge-number';

describe('knowledgeNumber', () => {
  it.each(['KB-0031', 'kb-31', 'KB 31', 'kb31', '0031', '31', '  31  '])('reads %j as entry 31, as the API does', (query) => {
    expect(knowledgeNumber(query)).toBe(31);
  });

  it.each(['payroll', 'KB-', '31a', 'KB-31-2', '', '٣١', 'KB-٠٠٣١'])('reads %j as no number', (query) => {
    expect(knowledgeNumber(query)).toBeNull();
  });

  it('writes numbers as four digits', () => {
    expect([8, 31, 12345].map(padNumber)).toEqual(['0008', '0031', '12345']);
  });
});
