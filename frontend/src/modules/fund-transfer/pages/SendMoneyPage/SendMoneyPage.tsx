import { useState, type FormEvent, type ReactNode } from 'react';
import { Link, useSearchParams } from 'react-router';
import { ApiError, errorDetail, isDefiniteRefusal } from '@/core/http';
import { useAccounts } from '@/modules/account-management';
import { SendMoneyTabs } from '@/modules/transaction-management';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { ResultPanel } from '@/shared/components/ResultPanel/ResultPanel';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { formatMoney } from '@/shared/lib/formatMoney';
import { transfersApi } from '../../api/transfersApi';
import { QuoteSummary } from '../../components/QuoteSummary/QuoteSummary';
import { TransferResult } from '../../components/TransferResult/TransferResult';
import { useFxQuote } from '../../hooks/useFx';
import { useCreateTransfer, usePartnerBanks } from '../../hooks/useTransfers';
import { CURRENCIES } from '../../lib/fx';
import {
  TransferErrorCodes,
  type BeneficiaryLookup,
  type CreateTransferRequest,
  type Transfer,
  type TransferType,
} from '../../types/transfer';
import styles from './SendMoneyPage.module.css';

const ACCOUNTS = { status: 'Active', branchCode: null, page: 1, pageSize: 50 } as const;

const SWITCHED_OFF: Record<TransferType, string> = {
  Internal: 'Transfers within the bank are switched off at the moment.',
  Interbank: 'Transfers to other banks are switched off at the moment.',
};

function QuotePreview(props: {
  readonly fxOff: boolean;
  readonly failed: boolean;
  readonly target: string;
  readonly onRetry: () => void;
  readonly children: ReactNode;
}) {
  if (props.fxOff) {
    return (
      <p className="form-error" role="alert">
        Sending money into {props.target || 'another currency'} is switched off at the moment. Send
        in your account&apos;s currency instead.
      </p>
    );
  }
  if (props.failed) {
    return (
      <p className="form-error" role="alert">
        We could not get an exchange rate.{' '}
        <button
          type="button"
          className="button button--small button--secondary"
          onClick={props.onRetry}
        >
          Get the rate again
        </button>
      </p>
    );
  }
  return <>{props.children ?? <p className="muted small">Getting the exchange rate…</p>}</>;
}

/** Customer: send money to someone at this bank or at another bank. */
export function SendMoneyPage() {
  const [searchParams] = useSearchParams();
  const accounts = useAccounts(ACCOUNTS);
  const banks = usePartnerBanks();
  const create = useCreateTransfer();

  const [type, setType] = useState<TransferType>('Internal');
  const [sourceId, setSourceId] = useState(searchParams.get('from') ?? '');
  const [accountNumber, setAccountNumber] = useState('');
  const [beneficiary, setBeneficiary] = useState<BeneficiaryLookup | null>(null);
  const [lookingUp, setLookingUp] = useState(false);
  const [beneficiaryName, setBeneficiaryName] = useState('');
  const [bankCode, setBankCode] = useState('');
  const [amount, setAmount] = useState('');
  const [remarks, setRemarks] = useState('');
  const [receiveCurrency, setReceiveCurrency] = useState('');
  // Learned from the API when the administrator has switched a transfer type off.
  const [switchedOff, setSwitchedOff] = useState<Partial<Record<TransferType, string>>>({});
  const [phase, setPhase] = useState<'form' | 'confirm'>('form');
  const [result, setResult] = useState<Transfer | null>(null);
  const [error, setError] = useState<string | null>(null);
  /** Refused: certainly nothing happened. Otherwise the answer was lost. */
  const [failure, setFailure] = useState<{ refused: boolean; message: string } | null>(null);

  const sources = accounts.data?.items ?? [];
  const source = sources.find((a) => a.accountId === sourceId) ?? sources[0];
  const bank = bankCode || banks.data?.[0]?.code || '';
  const bankName = banks.data?.find((b) => b.code === bank)?.name ?? bank;
  const value = Number(amount);
  const validAmount = Number.isFinite(value) && value > 0 && /^\d+(\.\d{1,2})?$/.test(amount);
  // The currency the recipient gets: their account's (internal) or the one chosen (interbank).
  const targetCurrency =
    type === 'Internal' ? beneficiary?.currency : receiveCurrency || source?.currency;
  const crossCurrency = Boolean(source && targetCurrency && targetCurrency !== source.currency);
  const quote = useFxQuote(
    crossCurrency ? source?.currency : undefined,
    crossCurrency ? targetCurrency : undefined,
    validAmount ? value : 0,
  );
  const fxOff =
    quote.error instanceof ApiError && quote.error.code === TransferErrorCodes.fxDisabled;
  const quoteProblem = crossCurrency && validAmount && quote.isError;
  const ready =
    Boolean(source) &&
    validAmount &&
    !switchedOff[type] &&
    !quoteProblem &&
    (!crossCurrency || quote.data !== undefined) &&
    (type === 'Internal'
      ? beneficiary !== null
      : beneficiaryName.trim() !== '' && /^\d{6,20}$/.test(accountNumber) && bank !== '');

  function switchType(next: TransferType) {
    setType(next);
    setBeneficiary(null);
    setError(null);
  }

  async function lookup() {
    setError(null);
    setBeneficiary(null);
    setLookingUp(true);
    try {
      setBeneficiary(await transfersApi.lookup(accountNumber));
    } catch (e) {
      setError(errorDetail(e, 'We could not find an active account with that number.'));
    } finally {
      setLookingUp(false);
    }
  }

  async function send() {
    if (!source) {
      return;
    }
    setError(null);
    const request: CreateTransferRequest =
      type === 'Internal'
        ? {
            sourceAccountId: source.accountId,
            type,
            amount: value,
            remarks: remarks.trim() || null,
            destinationAccountNumber: accountNumber,
          }
        : {
            sourceAccountId: source.accountId,
            type,
            amount: value,
            remarks: remarks.trim() || null,
            beneficiaryName: beneficiaryName.trim(),
            beneficiaryAccountNumber: accountNumber,
            bankCode: bank,
            destinationCurrency: targetCurrency ?? source.currency,
          };
    try {
      setResult(await create.mutateAsync(request));
    } catch (e) {
      if (e instanceof ApiError && e.code === TransferErrorCodes.internalDisabled) {
        setSwitchedOff((x) => ({ ...x, Internal: e.detail ?? SWITCHED_OFF.Internal }));
      } else if (e instanceof ApiError && e.code === TransferErrorCodes.interbankDisabled) {
        setSwitchedOff((x) => ({ ...x, Interbank: e.detail ?? SWITCHED_OFF.Interbank }));
      }
      setFailure({
        refused: isDefiniteRefusal(e),
        message: errorDetail(e, 'Your transfer could not be sent.'),
      });
      setPhase('form');
    }
  }

  function reset() {
    setResult(null);
    setPhase('form');
    setAccountNumber('');
    setBeneficiary(null);
    setBeneficiaryName('');
    setAmount('');
    setRemarks('');
    setReceiveCurrency('');
  }

  if (create.isPending && source) {
    return (
      <>
        <PageHeader heading="Send money" />
        <ResultPanel
          state="processing"
          title="Sending your money…"
          amount={formatMoney(value, source.currency)}
        >
          <p className="muted">Please keep this page open.</p>
        </ResultPanel>
      </>
    );
  }

  if (failure) {
    return (
      <>
        <PageHeader heading="Send money" />
        <ResultPanel
          state="failure"
          title={failure.refused ? 'Transfer not sent' : 'We could not confirm your transfer'}
          actions={
            failure.refused ? (
              <button type="button" className="button" onClick={() => setFailure(null)}>
                Change details
              </button>
            ) : (
              <Link className="button" to="/money/activity">
                Check transactions
              </Link>
            )
          }
        >
          <p>{failure.message}</p>
          <p className="muted">
            {failure.refused
              ? 'No money was taken from your account.'
              : 'It may have been sent. Check your transactions before you try again, so you do not pay twice.'}
          </p>
        </ResultPanel>
      </>
    );
  }

  if (result) {
    return (
      <>
        <PageHeader heading="Send money" />
        <TransferResult
          sent={result}
          actions={
            <>
              <Link className="button" to="/money/overview">
                Done
              </Link>
              <button type="button" className="button button--secondary" onClick={reset}>
                Send another
              </button>
            </>
          }
        />
      </>
    );
  }

  if (accounts.isPending) {
    return <StateMessage state="loading" message="Loading your accounts…" />;
  }
  if (accounts.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(accounts.error, 'Your accounts could not be loaded.')}
        onRetry={() => void accounts.refetch()}
      />
    );
  }
  if (sources.length === 0) {
    return (
      <>
        <PageHeader heading="Send money" />
        <StateMessage
          state="empty"
          message="You need an active account before you can send money."
        />
      </>
    );
  }

  if (phase === 'confirm' && source) {
    return (
      <>
        <PageHeader heading="Check and confirm" />
        <section className="card stack" style={{ maxInlineSize: '40rem' }}>
          <dl className={styles.summary}>
            <div>
              <dt>From</dt>
              <dd className="mono">{source.maskedAccountNumber}</dd>
            </div>
            <div>
              <dt>To</dt>
              <dd>
                {type === 'Internal' ? beneficiary?.holderName : beneficiaryName}
                <div className="muted small mono">
                  {type === 'Internal'
                    ? beneficiary?.accountNumberMasked
                    : `${bankName} · ${accountNumber}`}
                </div>
              </dd>
            </div>
            <div>
              <dt>Amount</dt>
              <dd className={styles.bigAmount}>{formatMoney(value, source.currency)}</dd>
            </div>
            {remarks.trim() && (
              <div>
                <dt>Note</dt>
                <dd>{remarks.trim()}</dd>
              </div>
            )}
          </dl>
          {crossCurrency && quote.data && <QuoteSummary quote={quote.data} />}
          {crossCurrency && (
            <p className="muted small">
              The rate can change before you confirm; the bank uses its rate at the moment you send.
            </p>
          )}
          <div className="form-actions">
            <button
              type="button"
              className="button button--secondary"
              onClick={() => setPhase('form')}
            >
              Edit
            </button>
            <button type="button" className="button" onClick={() => void send()}>
              Send {formatMoney(value, source.currency)}
            </button>
          </div>
        </section>
      </>
    );
  }

  function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (ready) {
      setError(null);
      setPhase('confirm');
    }
  }

  return (
    <>
      <PageHeader
        heading="Send money"
        description="Pay someone at our bank or at another bank, in your currency or theirs."
      />
      {sources.length > 1 && <SendMoneyTabs />}
      <form
        className="card stack"
        style={{ maxInlineSize: '44rem' }}
        onSubmit={onSubmit}
        noValidate
      >
        <div className={styles.tabs} role="tablist" aria-label="Recipient's bank">
          {(['Internal', 'Interbank'] as const).map((t) => (
            <button
              key={t}
              type="button"
              role="tab"
              aria-selected={type === t}
              className={styles.tab}
              onClick={() => switchType(t)}
            >
              {t === 'Internal' ? 'Within our bank' : 'To another bank'}
              {switchedOff[t] && <span className="visually-hidden"> (switched off)</span>}
            </button>
          ))}
        </div>
        {switchedOff[type] && (
          <p className={styles.notice} role="status">
            {switchedOff[type]}
          </p>
        )}

        <div className="field">
          <label htmlFor="source">From</label>
          <select
            id="source"
            value={source?.accountId}
            onChange={(e) => setSourceId(e.target.value)}
          >
            {sources.map((a) => (
              <option key={a.accountId} value={a.accountId}>
                {a.maskedAccountNumber} · {a.accountTypeCode} · {a.currency}
              </option>
            ))}
          </select>
        </div>

        {type === 'Internal' ? (
          <div className="field">
            <label htmlFor="destination">Recipient&apos;s account number</label>
            <div className={styles.lookup}>
              <input
                id="destination"
                inputMode="numeric"
                maxLength={12}
                value={accountNumber}
                onChange={(e) => {
                  setAccountNumber(e.target.value.replace(/\D/g, ''));
                  setBeneficiary(null);
                }}
                aria-describedby="destination-hint"
              />
              <button
                type="button"
                className="button button--secondary"
                disabled={accountNumber.length !== 12 || lookingUp}
                onClick={() => void lookup()}
              >
                {lookingUp ? 'Checking…' : 'Check'}
              </button>
            </div>
            <span id="destination-hint" className="field-hint">
              12 digits. We&apos;ll show the account holder&apos;s name so you can confirm it.
            </span>
            {beneficiary && (
              <div className={styles.payee} role="status">
                <span className={styles.payeeAvatar} aria-hidden="true">
                  {beneficiary.holderName.charAt(0)}
                </span>
                <div>
                  <strong>{beneficiary.holderName}</strong>
                  <div className="muted small mono">
                    {beneficiary.accountNumberMasked} · {beneficiary.currency}
                  </div>
                </div>
              </div>
            )}
          </div>
        ) : (
          <div className="form-grid">
            <div className="field field--full">
              <label htmlFor="beneficiary-name">Recipient&apos;s name</label>
              <input
                id="beneficiary-name"
                value={beneficiaryName}
                onChange={(e) => setBeneficiaryName(e.target.value)}
                maxLength={140}
              />
            </div>
            <div className="field">
              <label htmlFor="bank">Bank</label>
              <select id="bank" value={bank} onChange={(e) => setBankCode(e.target.value)}>
                {(banks.data ?? []).map((b) => (
                  <option key={b.code} value={b.code}>
                    {b.name}
                  </option>
                ))}
              </select>
            </div>
            <div className="field">
              <label htmlFor="receive-currency">They receive in</label>
              <select
                id="receive-currency"
                value={targetCurrency ?? ''}
                onChange={(e) => setReceiveCurrency(e.target.value)}
              >
                {CURRENCIES.map((c) => (
                  <option key={c} value={c}>
                    {c}
                  </option>
                ))}
              </select>
            </div>
            {banks.data && banks.data.length === 0 && (
              <p className="field field--full muted small">
                No other banks can be reached at the moment.
              </p>
            )}
            <div className="field">
              <label htmlFor="external-account">Account number</label>
              <input
                id="external-account"
                inputMode="numeric"
                maxLength={20}
                value={accountNumber}
                onChange={(e) => setAccountNumber(e.target.value.replace(/\D/g, ''))}
              />
            </div>
          </div>
        )}

        <div className="form-grid">
          <div className="field">
            <label htmlFor="amount">Amount{source ? ` (${source.currency})` : ''}</label>
            <input
              id="amount"
              inputMode="decimal"
              value={amount}
              onChange={(e) => setAmount(e.target.value.replace(/[^\d.]/g, ''))}
              aria-invalid={amount !== '' && !validAmount ? true : undefined}
            />
          </div>
          <div className="field">
            <label htmlFor="remarks">Note (optional)</label>
            <input
              id="remarks"
              value={remarks}
              maxLength={140}
              onChange={(e) => setRemarks(e.target.value)}
            />
          </div>
        </div>

        {crossCurrency && validAmount && (
          <QuotePreview
            fxOff={fxOff}
            failed={quote.isError && !fxOff}
            onRetry={() => void quote.refetch()}
            target={targetCurrency ?? ''}
          >
            {quote.data && <QuoteSummary quote={quote.data} stale={quote.isFetching} />}
          </QuotePreview>
        )}
        {crossCurrency && !validAmount && (
          <p className="muted small">
            Enter an amount to see how much they get in {targetCurrency}.
          </p>
        )}

        {error && (
          <p className="form-error" role="alert">
            {error}
          </p>
        )}
        <div className="form-actions">
          <button type="submit" className="button" disabled={!ready}>
            Continue
          </button>
        </div>
      </form>
    </>
  );
}
