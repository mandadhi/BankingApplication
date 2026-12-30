import { useId, useState } from 'react';
import { Link } from 'react-router';
import { BANK_NAME } from '@/core/config';
import { CURRENCIES, formatRate, type Currency } from '@/modules/fund-transfer';
import { formatMoney } from '@/shared/lib/formatMoney';
import '@/styles/fonts/fonts.css';
import { exampleQuote, EXAMPLE_MARGIN_PERCENT } from './exampleRates';
import styles from './LandingPage.module.css';

const HERO_EXAMPLE = { amount: 250, from: 'EUR', to: 'USD' } as const;

/** Public home for signed-out visitors: what the bank offers and how to start. */
export function LandingPage() {
  return (
    <div className={styles.page}>
      <a className={styles.skip} href="#main-content">
        Skip to main content
      </a>
      <Opening />
      <main id="main-content" className={styles.flow}>
        <HowItWorks />
        <ReviewDetail />
        <Calculator />
        <TwoWays />
        <LargeTransfers />
        <Accounts />
        <ForStaff />
        <Questions />
        <Closing />
      </main>
      <Footer />
    </div>
  );
}

function Opening() {
  const hero = exampleQuote(HERO_EXAMPLE.amount, HERO_EXAMPLE.from, HERO_EXAMPLE.to);
  return (
    <header className={styles.opening}>
      <nav className={styles.menu} aria-label="Main">
        <a href="#how">How it works</a>
        <a href="#send">Sending money</a>
        <Link to="/" rel="home" className={styles.home} aria-current="page">
          {BANK_NAME}
        </Link>
        <a href="#rates">Exchange rates</a>
        <Link to="/sign-in">Sign in</Link>
      </nav>

      <h1 className={styles.title}>A bank account you open online</h1>
      <p className={styles.context}>
        Apply from home. Our staff check your details, then you can pay people at {BANK_NAME} and at
        other banks, in dollars, euros, pounds or rupees.
      </p>

      <figure className={styles.slip} aria-label="Example transfer between currencies">
        <p className={styles.slipLabel}>Example</p>
        <dl>
          <div>
            <dt>You send</dt>
            <dd>{formatMoney(HERO_EXAMPLE.amount, HERO_EXAMPLE.from)}</dd>
          </div>
          <div>
            <dt>They get</dt>
            <dd>{formatMoney(hero.received, HERO_EXAMPLE.to)}</dd>
          </div>
        </dl>
        <figcaption>
          1 EUR = {formatRate(hero.rate)} USD, including the {EXAMPLE_MARGIN_PERCENT}% exchange
          margin
        </figcaption>
      </figure>

      <div className={styles.action}>
        <Link to="/sign-up" className={styles.button}>
          <span>Open an account</span>
        </Link>
      </div>
    </header>
  );
}

const STAGES = [
  {
    name: 'Apply',
    text: 'Create a sign-in, add your personal details and choose a savings, current or salary account.',
  },
  {
    name: 'Staff review',
    text: 'A member of staff at the branch you picked checks your application.',
  },
  {
    name: 'Ready to use',
    text: 'Once it is approved, the account is active. Send and receive money straight away.',
  },
] as const;

function HowItWorks() {
  return (
    <section id="how" className={styles.how} aria-labelledby="how-heading">
      <h2 id="how-heading" className={styles.heading}>
        How opening an account works
      </h2>
      <ol className={styles.track}>
        {STAGES.map((stage, index) => (
          <li key={stage.name} data-current={index === 1 ? true : undefined}>
            <span className={styles.dot} aria-hidden="true" />
            <h3>{stage.name}</h3>
            <p>{stage.text}</p>
          </li>
        ))}
      </ol>
    </section>
  );
}

function ReviewDetail() {
  return (
    <div className={styles.detail}>
      <div
        className={styles.detailWork}
        role="img"
        aria-label="An application shown as under review, with its status history"
      >
        <p className={styles.detailStatus}>
          <span className={styles.pulse} aria-hidden="true" /> Under review
        </p>
        <ul>
          <li>
            <span>Application sent</span>
            <span>Savings account · USD</span>
          </li>
          <li>
            <span>With branch staff</span>
            <span>You will see the decision here</span>
          </li>
        </ul>
      </div>
      <p className={styles.detailCaption}>
        You can follow your application in your account. If staff decline it, the reason is shown
        there too.
      </p>
    </div>
  );
}

function Calculator() {
  const id = useId();
  const [amount, setAmount] = useState('250');
  const [from, setFrom] = useState<Currency>('EUR');
  const [to, setTo] = useState<Currency>('USD');
  const value = Number(amount);
  const valid = amount !== '' && Number.isFinite(value) && value > 0 && value <= 1_000_000;
  const quote = exampleQuote(valid ? value : 0, from, to);

  return (
    <section id="rates" className={styles.calc} aria-labelledby={`${id}-heading`}>
      <h2 id={`${id}-heading`} className={styles.heading}>
        See what they receive before you send
      </h2>
      <form
        className={styles.calcWork}
        onSubmit={(e) => e.preventDefault()}
        aria-describedby={`${id}-note`}
      >
        <div className={styles.calcSide}>
          <label htmlFor={`${id}-amount`}>You send</label>
          <div className={styles.money}>
            <input
              id={`${id}-amount`}
              inputMode="decimal"
              value={amount}
              onChange={(e) => setAmount(e.target.value.replace(/[^\d.]/g, ''))}
              aria-invalid={!valid ? true : undefined}
            />
            <select
              aria-label="Currency you send"
              value={from}
              onChange={(e) => setFrom(e.target.value as Currency)}
            >
              {CURRENCIES.map((c) => (
                <option key={c}>{c}</option>
              ))}
            </select>
          </div>
        </div>
        <button
          type="button"
          className={styles.swap}
          onClick={() => {
            setFrom(to);
            setTo(from);
          }}
        >
          Swap<span className="visually-hidden"> currencies</span>
        </button>
        <div className={styles.calcSide}>
          <span className={styles.calcLabel} id={`${id}-out`}>
            They get
          </span>
          <div className={styles.money}>
            <output className={styles.result} aria-labelledby={`${id}-out`} aria-live="polite">
              {valid ? formatMoney(quote.received, to) : '—'}
            </output>
            <select
              aria-label="Currency they get"
              value={to}
              onChange={(e) => setTo(e.target.value as Currency)}
            >
              {CURRENCIES.map((c) => (
                <option key={c}>{c}</option>
              ))}
            </select>
          </div>
        </div>
        <p className={styles.calcRate}>
          {from === to
            ? 'Same currency: no exchange margin.'
            : `1 ${from} = ${formatRate(quote.rate)} ${to}, including the ${quote.margin}% margin`}
        </p>
      </form>
      <p id={`${id}-note`} className={styles.calcNote}>
        These are example rates, not today’s. When you send money, the bank’s current rate and the
        amount they get are shown before you confirm.
      </p>
      <div className={styles.calcAction}>
        <Link to="/sign-up" className={styles.button}>
          <span>Open an account</span>
        </Link>
      </div>
    </section>
  );
}

function TwoWays() {
  return (
    <section id="send" className={styles.ways} aria-labelledby="ways-heading">
      <h2 id="ways-heading" className={styles.heading}>
        Two ways to send money
      </h2>
      <p className={styles.sample}>Example transfers</p>
      <div className={styles.way}>
        <TransferRow to="Daniel O." meta="Within the bank" status="Completed" tone="done" />
        <p>
          <strong>Within {BANK_NAME}.</strong> Enter the 12-digit account number and we show the
          holder’s name so you can check it. The money arrives straight away, even in another
          currency.
        </p>
      </div>
      <div className={styles.way}>
        <TransferRow to="Lena Fischer" meta="Northwind Bank" status="On its way" tone="moving" />
        <p>
          <strong>To another bank.</strong> Pick the bank and the currency they should receive. The
          transfer shows as on its way until the other bank accepts it; if it is returned, the money
          goes back to your account.
        </p>
      </div>
    </section>
  );
}

function TransferRow(props: {
  to: string;
  meta: string;
  status: string;
  tone: 'done' | 'moving' | 'held';
}) {
  return (
    <div className={styles.row} data-tone={props.tone}>
      <span className={styles.rowAvatar} aria-hidden="true">
        {props.to.charAt(0)}
      </span>
      <span>
        <strong>{props.to}</strong>
        <span className={styles.rowMeta}>{props.meta}</span>
      </span>
      <span className={styles.rowStatus}>{props.status}</span>
    </div>
  );
}

function LargeTransfers() {
  return (
    <section className={styles.limit} aria-labelledby="limit-heading">
      <div>
        <h2 id="limit-heading" className={styles.subheading}>
          Large transfers get a second look
        </h2>
        <p>
          Above a limit the bank sets, a member of staff checks a transfer before any money leaves
          your account. Nobody can approve a transfer they sent themselves, and each account has a
          daily limit.
        </p>
      </div>
      <div className={styles.limitWork}>
        <p className={styles.sample}>Example transfer</p>
        <TransferRow
          to="Mei Tanaka"
          meta="Nothing taken from your balance yet"
          status="Being checked"
          tone="held"
        />
      </div>
    </section>
  );
}

function Accounts() {
  return (
    <section className={styles.accounts} aria-labelledby="accounts-heading">
      <h2 id="accounts-heading" className={styles.subheading}>
        Accounts you can open
      </h2>
      <dl className={styles.records}>
        <div>
          <dt>Savings account</dt>
          <dd>For money you want to keep aside.</dd>
        </div>
        <div>
          <dt>Current account</dt>
          <dd>For everyday payments and transfers.</dd>
        </div>
        <div>
          <dt>Salary account</dt>
          <dd>For receiving your pay.</dd>
        </div>
        <div>
          <dt>Currencies</dt>
          <dd>US dollar, euro, British pound or Indian rupee. Choose one per account.</dd>
        </div>
      </dl>
    </section>
  );
}

function ForStaff() {
  return (
    <section className={styles.staff} aria-labelledby="staff-heading">
      <h2 id="staff-heading" className={styles.subheading}>
        For bank staff
      </h2>
      <p className={styles.staffLead}>
        Staff sign in at the same place and get a workspace for their role.
      </p>
      <dl className={styles.records}>
        <div>
          <dt>Tellers</dt>
          <dd>A work queue with account applications and transfers to check, and the cash desk.</dd>
        </div>
        <div>
          <dt>Branch managers</dt>
          <dd>
            Who is working on what right now, task assignment and branch results against targets.
          </dd>
        </div>
        <div>
          <dt>Administrators</dt>
          <dd>
            Figures for the whole bank, monthly targets, exchange rates, partner banks and every
            limit and switch.
          </dd>
        </div>
      </dl>
      <Link to="/sign-in" className={styles.textLink}>
        Staff sign-in
      </Link>
    </section>
  );
}

const QUESTIONS = [
  {
    q: 'What do I need to apply?',
    a: 'Your name, email, phone number, date of birth, address and national ID number. You need to be 18 or older.',
  },
  {
    q: 'How long does approval take?',
    a: 'It depends on when staff at your branch review it. You can follow the status in your account, and the account is ready as soon as it is approved.',
  },
  {
    q: 'Can I send money in another currency?',
    a: 'Yes, when the bank has cross-currency transfers switched on. You see the rate, the margin and the amount they get before you confirm.',
  },
  {
    q: 'What if a transfer to another bank does not go through?',
    a: 'If the other bank returns it, the full amount goes back to your account and the transfer shows as returned.',
  },
  {
    q: 'Is there a limit on how much I can send?',
    a: 'Yes. Each account has a daily limit set by the bank. If a transfer would go over it, you are told how much you can still send that day.',
  },
] as const;

function Questions() {
  return (
    <section className={styles.faq} aria-labelledby="faq-heading">
      <h2 id="faq-heading" className={styles.subheading}>
        Questions
      </h2>
      <div className={styles.faqList}>
        {QUESTIONS.map((item) => (
          <details key={item.q}>
            <summary>{item.q}</summary>
            <p>{item.a}</p>
          </details>
        ))}
      </div>
    </section>
  );
}

function Closing() {
  return (
    <section className={styles.closing} aria-labelledby="closing-heading">
      <h2 id="closing-heading" className={styles.heading}>
        Open your account
      </h2>
      <p>Create your sign-in, add your details and choose an account. Staff take it from there.</p>
      <div className={styles.closingActions}>
        <Link to="/sign-up" className={styles.button}>
          <span>Open an account</span>
        </Link>
        <Link to="/sign-in" className={styles.textLink}>
          I already have an account
        </Link>
      </div>
    </section>
  );
}

function Footer() {
  return (
    <footer className={styles.footer}>
      <span className={styles.footerName}>{BANK_NAME}</span>
      <nav aria-label="Footer">
        <Link to="/sign-in">Sign in</Link>
        <Link to="/sign-up">Open an account</Link>
      </nav>
      <p>Exchange rates on this page are examples.</p>
    </footer>
  );
}
