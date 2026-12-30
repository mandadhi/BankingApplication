import { roleLabel } from './roleLabel';

describe('roleLabel', () => {
  it('names the role in plain words and adds the branches a staff member serves', () => {
    expect(
      roleLabel({
        roles: ['Teller'],
        scope: { isGlobal: false, customerId: null, branchCodes: ['BR001'] },
      }),
    ).toBe('Teller · BR001');
    expect(
      roleLabel({
        roles: ['Customer'],
        scope: { isGlobal: false, customerId: 'c', branchCodes: [] },
      }),
    ).toBe('Customer');
    expect(
      roleLabel({
        roles: ['BankAdmin'],
        scope: { isGlobal: true, customerId: null, branchCodes: [] },
      }),
    ).toBe('Bank admin');
  });
});
