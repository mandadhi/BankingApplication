import { useId, useState } from 'react';

interface ReasonActionProps {
  /** Button that opens the form, e.g. "Reject". */
  readonly label: string;
  /** Confirm button inside the form, e.g. "Reject application". */
  readonly confirmLabel: string;
  readonly tone?: 'danger' | 'secondary';
  readonly busy?: boolean;
  readonly onConfirm: (reason: string) => void;
}

/** An action that requires a written reason (reject, freeze, unfreeze). The reason is recorded in the history. */
export function ReasonAction({
  label,
  confirmLabel,
  tone = 'danger',
  busy,
  onConfirm,
}: ReasonActionProps) {
  const id = useId();
  const [open, setOpen] = useState(false);
  const [reason, setReason] = useState('');

  if (!open) {
    return (
      <button type="button" className={`button button--${tone}`} onClick={() => setOpen(true)}>
        {label}
      </button>
    );
  }

  return (
    <div className="stack" style={{ inlineSize: '100%' }}>
      <div className="field">
        <label htmlFor={id}>Reason</label>
        <textarea
          id={id}
          rows={3}
          maxLength={500}
          value={reason}
          onChange={(e) => setReason(e.target.value)}
          autoFocus
        />
      </div>
      <div className="form-actions">
        <button type="button" className="button button--secondary" onClick={() => setOpen(false)}>
          Cancel
        </button>
        <button
          type="button"
          className={`button button--${tone}`}
          disabled={!reason.trim() || busy}
          onClick={() => onConfirm(reason.trim())}
        >
          {confirmLabel}
        </button>
      </div>
    </div>
  );
}
