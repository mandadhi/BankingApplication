import { QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { createTestQueryClient, jsonResponse, mockFetch } from '@/test/helpers';
import { settingsKeys } from '../../api/settingsApi';
import { useSettings } from '../../hooks/useSettings';
import type { Setting, SettingGroup } from '../../types/settings';
import { SettingRow } from './SettingRow';

const toggle: Setting = {
  key: 'transfers.interbank.enabled',
  label: 'Transfers to other banks',
  description: 'Customers can send money to partner banks.',
  type: 'Boolean',
  value: 'true',
  defaultValue: 'true',
  min: null,
  max: null,
  unit: null,
  updatedBy: null,
  updatedAtUtc: null,
};

const limit: Setting = {
  key: 'transfers.dailyLimit',
  label: 'Daily limit per account',
  description: 'Most one account may send per day.',
  type: 'Decimal',
  value: '50000',
  defaultValue: '50000',
  min: 0,
  max: 1000000,
  unit: 'account currency',
  updatedBy: null,
  updatedAtUtc: null,
};

function Rows({ canEdit }: { readonly canEdit: boolean }) {
  const { data } = useSettings();
  return (
    <>
      {data?.[0].settings.map((s) => (
        <SettingRow key={s.key} setting={s} canEdit={canEdit} />
      ))}
    </>
  );
}

function renderRows(canEdit = true) {
  const client = createTestQueryClient();
  const groups: SettingGroup[] = [{ category: 'Transfers', settings: [toggle, limit] }];
  client.setQueryData(settingsKeys.all, groups);
  render(
    <QueryClientProvider client={client}>
      <Rows canEdit={canEdit} />
    </QueryClientProvider>,
  );
  return client;
}

describe('SettingRow', () => {
  it('switches a Boolean setting optimistically and rolls back when the API refuses', async () => {
    let release: (r: Response) => void = () => {};
    mockFetch((_url, init) =>
      init.method === 'GET'
        ? new Promise<Response>(() => {})
        : new Promise<Response>((resolve) => (release = resolve)),
    );
    renderRows();

    const control = screen.getByRole('switch', { name: 'Transfers to other banks' });
    expect(control).toBeChecked();
    await userEvent.click(control);
    expect(control).not.toBeChecked();

    release(
      jsonResponse({ title: 'x', status: 422, code: 'settings.invalid_value', detail: 'No.' }, 422),
    );
    await vi.waitFor(() => expect(control).toBeChecked());
  });

  it('validates numbers against min and max and saves the new value', async () => {
    const fetch = mockFetch((_url, init) =>
      init.method === 'GET'
        ? new Promise<Response>(() => {})
        : jsonResponse({
            ...limit,
            value: JSON.parse(String(init.body)).value,
            updatedBy: 'dev-admin',
          }),
    );
    renderRows();

    const input = screen.getByLabelText('Daily limit per account');
    const save = screen.getByRole('button', { name: 'Save' });
    expect(save).toBeDisabled();

    await userEvent.clear(input);
    await userEvent.type(input, '2000000');
    expect(screen.getByRole('alert')).toHaveTextContent('Enter 1,000,000 or less.');
    expect(save).toBeDisabled();

    await userEvent.clear(input);
    await userEvent.type(input, '25000');
    await userEvent.click(save);
    const put = () => fetch.mock.calls.find(([, init]) => init?.method === 'PUT');
    await vi.waitFor(() => expect(put()).toBeDefined());
    const [url, init] = put()!;
    expect(String(url)).toMatch(/settings\/transfers\.dailyLimit$/);
    expect(JSON.parse(String(init?.body))).toEqual({ value: '25000' });
    expect(await screen.findByRole('button', { name: 'Reset to default' })).toBeInTheDocument();
  });

  it('is read-only without settings.manage', () => {
    renderRows(false);
    expect(screen.queryByRole('switch')).toBeNull();
    expect(screen.getByText('On')).toBeInTheDocument();
    expect(screen.getByText('50,000 account currency')).toBeInTheDocument();
  });
});
