import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { Outlet } from 'react-router';
import { authStore, RequireAuth } from '@/core/auth';
import { jsonResponse, mockFetch, renderRoutes, validToken } from '@/test/helpers';
import type { CustomerApplication, CustomerDocument, CustomerProfile } from '../types/customer';
import { customerRoutes } from '../routes';

const profile: CustomerProfile = {
  customerId: 'c1',
  customerNumber: 'C00000001',
  status: 'Prospect',
  firstName: 'Asha',
  lastName: 'Rao',
  fullName: 'Asha Rao',
  email: 'asha@example.com',
  phone: '+1 555 0100',
  dateOfBirth: '1990-05-01',
  addressLine: '1 Main St',
  city: 'Springfield',
  postalCode: '12345',
  country: 'USA',
  nationalIdMasked: '••••1234',
  occupation: 'Engineer',
  kycStatus: 'Pending',
  kycExpiresOn: null,
  homeBranchCode: 'BR001',
  mailingAddress: null,
  createdAtUtc: '2026-12-01T09:00:00Z',
  updatedAtUtc: '2026-12-01T09:00:00Z',
};

const application: CustomerApplication = {
  applicationId: 'a1',
  customerId: 'c1',
  customerNumber: 'C00000001',
  customerName: 'Asha Rao',
  branchCode: 'BR001',
  channel: 'Online',
  status: 'UnderReview',
  note: null,
  submittedBy: 'dev-customer',
  submittedAtUtc: '2026-12-02T09:00:00Z',
  reviewedBy: 'dev-manager',
  decidedAtUtc: null,
  history: [
    {
      fromStatus: null,
      toStatus: 'Submitted',
      note: null,
      actor: 'dev-customer',
      occurredAtUtc: '2026-12-02T09:00:00Z',
    },
  ],
};

const passport: CustomerDocument = {
  documentId: 'd1',
  customerId: 'c1',
  category: 'Identity',
  type: 'Passport',
  numberMasked: '••••4567',
  expiresOn: '2030-01-31',
  fileName: 'passport.pdf',
  contentType: 'application/pdf',
  sizeBytes: 100,
  status: 'Pending',
  rejectionReason: null,
  uploadedBy: 'dev-customer',
  uploadedAtUtc: '2026-12-02T08:00:00Z',
  reviewedBy: null,
  reviewedAtUtc: null,
};

const STAFF = ['customers.read', 'customers.view', 'customers.register'];
const MANAGER = [
  ...STAFF,
  'customers.manage',
  'customers.applications.review',
  'customers.kyc.review',
  'customers.audit.read',
];
const paged = (items: readonly unknown[]) => ({
  items,
  page: 1,
  pageSize: 20,
  totalCount: items.length,
  totalPages: 1,
});

/** Answers by "METHOD path", without the query string. Anything not listed gets an empty list. */
function open(path: string, permissions: readonly string[], answers: Record<string, unknown>) {
  const fetchMock = mockFetch((url, init) => {
    const call = `${init.method ?? 'GET'} ${url.replace('/api/v1/', '')}`;
    if (call === 'GET me') {
      return jsonResponse({
        subjectId: 'me',
        roles: [],
        permissions,
        scope: { isGlobal: false, customerId: null, branchCodes: ['BR001'] },
      });
    }
    const answer = answers[call.split('?')[0]] ?? [];
    return answer instanceof Response ? answer.clone() : jsonResponse(answer);
  });
  authStore.signInWithDevelopmentToken(validToken());
  renderRoutes(
    [
      {
        element: (
          <RequireAuth>
            <Outlet />
          </RequireAuth>
        ),
        children: [{ path: '/customers', children: customerRoutes }],
      },
    ],
    [path],
  );
  const sent = (call: string) =>
    fetchMock.mock.calls.filter(
      ([url, init]) => `${init?.method ?? 'GET'} ${String(url).replace('/api/v1/', '')}` === call,
    );
  return { fetchMock, sent };
}

describe('customer pages', () => {
  // The routes load their pages lazily: load them once up front so that no test waits for the compiler.
  beforeAll(async () => {
    await Promise.all(Object.values(import.meta.glob('./*/*Page.tsx')).map((load) => load()));
  }, 30_000);
  afterEach(() => authStore.signOut());

  it('filters and sorts the directory on the server', async () => {
    const { fetchMock } = open('/customers', STAFF, { 'GET customers': paged([profile]) });
    expect(await screen.findByRole('link', { name: 'Asha Rao' })).toHaveAttribute(
      'href',
      '/customers/c1',
    );
    expect(screen.getByRole('link', { name: 'Register a customer' })).toBeInTheDocument();

    await userEvent.selectOptions(screen.getByLabelText('Status'), 'Prospect');
    await userEvent.selectOptions(screen.getByLabelText('Order by'), 'Newest first');
    await userEvent.type(screen.getByLabelText('Search'), 'rao');
    await waitFor(() => {
      const last = new URL(String(fetchMock.mock.lastCall?.[0]), 'http://x').searchParams;
      expect(Object.fromEntries(last)).toEqual({
        search: 'rao',
        status: 'Prospect',
        sort: 'Registered',
        descending: 'true',
        page: '1',
        pageSize: '20',
      });
    });
  });

  it('hides registration and decisions from auditors', async () => {
    open('/customers/c1', ['customers.read', 'customers.view', 'customers.audit.read'], {
      'GET customers/c1': profile,
      'GET customers/c1/kyc': { status: 'Pending', expiresOn: null, requirements: [], history: [] },
      'GET customers/c1/documents': [passport],
      'GET customers/c1/audit-history': paged([
        {
          action: 'Registered',
          relatedId: null,
          details: 'Online',
          actor: 'dev-customer',
          correlationId: null,
          occurredAtUtc: '2026-12-01T09:00:00Z',
        },
      ]),
      'GET customer-applications': paged([]),
    });
    expect(await screen.findByRole('cell', { name: 'Registered' })).toBeInTheDocument();
    expect(await screen.findByText('••••4567')).toBeInTheDocument();
    for (const name of ['Verify', 'Reject', 'Download', 'Upload document', 'Close customer']) {
      expect(screen.queryByRole('button', { name })).toBeNull();
    }
    expect(screen.queryByRole('link', { name: 'Edit details' })).toBeNull();
  });

  it('registers a customer at one of the employee’s branches', async () => {
    const { sent } = open('/customers/new', STAFF, {
      'GET branches': [
        { code: 'BR001', name: 'Central', city: 'Springfield' },
        { code: 'BR002', name: 'Harbour', city: 'Shelbyville' },
      ],
      'POST customers': jsonResponse(
        { title: 'Rule', status: 422, detail: 'This identity number is already registered.' },
        422,
      ),
    });
    const submit = await screen.findByRole('button', { name: 'Register customer' });
    expect(submit).toBeDisabled();
    await waitFor(() =>
      expect(within(screen.getByLabelText('Branch')).getAllByRole('option')).toHaveLength(1),
    );
    const values: Record<string, string> = {
      'First name': 'Asha',
      'Last name': 'Rao',
      Email: 'asha@example.com',
      Phone: '+1 555 0100',
      'Date of birth': '1990-05-01',
      Occupation: 'Engineer',
      Address: '1 Main St',
      City: 'Springfield',
      'Postal code': '12345',
      Country: 'USA',
      'Government ID number': 'AB-1234',
    };
    for (const [label, value] of Object.entries(values)) {
      await userEvent.type(screen.getByLabelText(label), value);
    }
    await userEvent.click(submit);
    expect(await screen.findByRole('alert')).toHaveTextContent('already registered');
    expect(JSON.parse(String(sent('POST customers')[0][1]?.body))).toMatchObject({
      branchCode: 'BR001',
      nationalId: 'AB-1234',
    });
  });

  it('lets a manager approve only when the applicant is verified', async () => {
    const answers: Record<string, unknown> = {
      'GET customer-applications/a1': application,
      'GET customers/c1': profile,
      'GET customers/c1/kyc': {
        status: 'Pending',
        expiresOn: null,
        requirements: [{ category: 'Identity', status: 'Pending' }],
        history: [],
      },
      'GET customers/c1/documents': [passport],
      'POST customer-documents/d1/verify': { ...passport, status: 'Verified' },
      'POST customer-applications/a1/approve': { ...application, status: 'Approved' },
    };
    const { sent } = open('/customers/applications/a1', MANAGER, answers);
    expect(await screen.findByRole('button', { name: 'Approve' })).toBeDisabled();

    answers['GET customers/c1'] = { ...profile, kycStatus: 'Verified' };
    await userEvent.click(await screen.findByRole('button', { name: 'Verify' }));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Approve' })).toBeEnabled());
    await userEvent.click(screen.getByRole('button', { name: 'Approve' }));
    await waitFor(() => expect(sent('POST customer-applications/a1/approve')).toHaveLength(1));
  });

  it('requires a reason to reject an application', async () => {
    const { sent } = open('/customers/applications/a1', MANAGER, {
      'GET customer-applications/a1': application,
      'GET customers/c1': profile,
      'GET customers/c1/kyc': { status: 'Pending', expiresOn: null, requirements: [], history: [] },
      'POST customer-applications/a1/reject': { ...application, status: 'Rejected' },
    });
    await userEvent.click(await screen.findByRole('button', { name: 'Reject' }));
    const confirm = screen.getByRole('button', { name: 'Reject application' });
    expect(confirm).toBeDisabled();
    await userEvent.type(screen.getByLabelText('Reason'), 'Duplicate person');
    await userEvent.click(confirm);
    await waitFor(() => expect(sent('POST customer-applications/a1/reject')).toHaveLength(1));
    expect(sent('POST customer-applications/a1/reject')[0][1]?.body).toBe(
      '{"reason":"Duplicate person"}',
    );
  });

  it('uploads a document as a form, checking size and required fields first', async () => {
    const { sent } = open('/customers/onboarding', ['customers.self'], {
      'GET customers/me': profile,
      'GET customers/c1/kyc': {
        status: 'Rejected',
        expiresOn: null,
        requirements: [
          { category: 'Identity', status: 'Rejected' },
          { category: 'Address', status: 'Missing' },
        ],
        history: [],
      },
      'GET customers/c1/documents': [
        { ...passport, status: 'Rejected', rejectionReason: 'Photo is unreadable' },
      ],
      'GET customer-applications': paged([]),
      'POST customers/c1/documents': passport,
    });
    expect(await screen.findByText('Reason: Photo is unreadable')).toBeInTheDocument();
    expect(await screen.findByText('Verification failed')).toBeInTheDocument();

    const submit = screen.getByRole('button', { name: 'Upload document' });
    const file = new File(['%PDF-1.7'], 'new.pdf', { type: 'application/pdf' });
    const large = new File(['x'], 'large.pdf', { type: 'application/pdf' });
    Object.defineProperty(large, 'size', { value: 6 * 1024 * 1024 });
    await userEvent.upload(screen.getByLabelText('File'), large);
    expect(screen.getByRole('alert')).toHaveTextContent('larger than 5 MB');
    await userEvent.upload(screen.getByLabelText('File'), file);
    expect(submit).toBeDisabled();
    await userEvent.type(screen.getByLabelText('Document number'), 'AB1234567');
    await userEvent.type(screen.getByLabelText('Expires on'), '2030-01-31');
    await userEvent.click(submit);

    await waitFor(() => expect(sent('POST customers/c1/documents')).toHaveLength(1));
    const [, init] = sent('POST customers/c1/documents')[0];
    const body = init?.body as FormData;
    expect([body.get('type'), body.get('documentNumber'), body.get('expiresOn')]).toEqual([
      'Passport',
      'AB1234567',
      '2030-01-31',
    ]);
    expect((body.get('file') as File).name).toBe('new.pdf');
    expect(new Headers(init?.headers).get('Content-Type')).toBeNull();
  });

  it('shows a customer what the bank is asking for and sends the answer', async () => {
    const asked = {
      ...application,
      status: 'InformationRequested',
      note: 'Please confirm your address.',
    };
    const { sent } = open('/customers/onboarding', ['customers.self'], {
      'GET customers/me': profile,
      'GET customers/c1/kyc': { status: 'Pending', expiresOn: null, requirements: [], history: [] },
      'GET customer-applications': paged([asked]),
      'GET customer-applications/a1': asked,
      'POST customer-applications/a1/resubmit': { ...application, status: 'Submitted' },
    });
    expect(await screen.findByText(/Please confirm your address/)).toBeInTheDocument();
    await userEvent.type(screen.getByLabelText('Your answer (optional)'), 'Confirmed');
    await userEvent.click(screen.getByRole('button', { name: 'Send back for review' }));
    await waitFor(() =>
      expect(sent('POST customer-applications/a1/resubmit')[0][1]?.body).toBe(
        '{"note":"Confirmed"}',
      ),
    );
  });

  it('shows the customer their accounts, joint ones included, and their latest transactions', async () => {
    open('/customers/profile', ['customers.self'], {
      'GET customers/me': { ...profile, status: 'Active', kycStatus: 'Verified' },
      'GET customers/c1/accounts': [
        {
          accountId: 'x1',
          maskedAccountNumber: '********0107',
          accountTypeCode: 'SAVINGS',
          currency: 'USD',
          branchCode: 'BR001',
          status: 'Active',
          holderRole: 'Secondary',
        },
      ],
      'GET customers/c1/transactions': [
        {
          entryId: 'e1',
          accountId: 'x2',
          maskedAccountNumber: '********0115',
          kind: 'Deposit',
          amount: 25,
          currency: 'USD',
          description: 'Cash deposit',
          postedAtUtc: '2026-12-10T09:00:00Z',
        },
      ],
    });
    const accounts = await screen.findByRole('table', { name: 'Your accounts' });
    expect(within(accounts).getByText('Joint holder')).toBeInTheDocument();
    const transactions = await screen.findByRole('table', { name: 'Your latest transactions' });
    expect(within(transactions).getByText('Cash deposit')).toBeInTheDocument();
    expect(screen.getByText('C00000001')).toBeInTheDocument();
  });

  it('locks what identifies a verified customer', async () => {
    open('/customers/profile/edit', ['customers.self'], {
      'GET customers/me': { ...profile, status: 'Active', kycStatus: 'Verified' },
    });
    expect(await screen.findByLabelText('First name')).toBeDisabled();
    expect(screen.getByLabelText('Date of birth')).toBeDisabled();
    expect(screen.getByLabelText('Government ID number')).toBeDisabled();
    expect(screen.getByLabelText('Phone')).toBeEnabled();
  });

  it('starts with the details form when there is no profile yet', async () => {
    open('/customers/profile', ['customers.self'], {
      'GET customers/me': jsonResponse({ title: 'Not found', status: 404 }, 404),
    });
    expect(await screen.findByRole('button', { name: 'Save details' })).toBeDisabled();
  });
});
