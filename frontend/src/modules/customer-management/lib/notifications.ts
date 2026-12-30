import type { CustomerNotification, NotificationKind } from '../types/customer';

interface NotificationText {
  readonly tone: 'success' | 'error' | 'info';
  readonly text: string;
  /** The page that shows more. */
  readonly to: string;
}

type Describe = (detail: string, relatedId: string) => NotificationText;

const ACTIVITY = '/money/activity';
const account = (id: string) => `/money/accounts/${id}`;
const success = (text: string, to: string): NotificationText => ({ tone: 'success', text, to });
const error = (text: string, to: string): NotificationText => ({ tone: 'error', text, to });

const TEXTS: Record<NotificationKind, Describe> = {
  AccountOpened: (d, id) => success(`Your new account ending ${d} is approved.`, account(id)),
  AccountDeclined: () =>
    error('Your account application was declined. See why.', '/accounts/my-applications'),
  AccountClosed: (d, id) => success(`Your account ending ${d} is closed.`, account(id)),
  ClosureDeclined: (d, id) =>
    error(`Your account ending ${d} was not closed. See why.`, account(id)),
  TransferCompleted: (d) => success(`Your transfer of ${d} has arrived.`, ACTIVITY),
  TransferDeclined: (d) =>
    error(`Your transfer of ${d} was declined. No money was taken.`, ACTIVITY),
  TransferFailed: (d) => error(`Your transfer of ${d} failed. No money was taken.`, ACTIVITY),
  TransferReturned: (d) =>
    error(`Your transfer of ${d} was returned. The money is back in your account.`, ACTIVITY),
  ApplicationApproved: () => success('Welcome! You are now verified.', '/customers/profile'),
  ApplicationDeclined: () =>
    error('Your customer application was declined. See why.', '/customers/onboarding'),
  InformationRequested: () => ({
    tone: 'info',
    text: 'We need more information for your application.',
    to: '/customers/onboarding',
  }),
  DocumentRejected: () =>
    error('A document was not accepted. Upload a new one.', '/customers/onboarding'),
};

/** Wording and target of a notification. Kinds added by a newer API get a general text. */
export function describeNotification(n: CustomerNotification): NotificationText {
  const describe = TEXTS[n.kind] as Describe | undefined;
  return (
    describe?.(n.detail ?? '', n.relatedId) ?? {
      tone: 'info',
      text: 'There is news about your accounts.',
      to: '/money/overview',
    }
  );
}
