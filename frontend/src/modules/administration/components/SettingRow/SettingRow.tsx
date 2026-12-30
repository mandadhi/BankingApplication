import { useId, useState, type FormEvent } from 'react';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { useUpdateSetting } from '../../hooks/useSettings';
import { displayValue, sameValue, validateNumber } from '../../lib/settingValue';
import type { Setting } from '../../types/settings';
import styles from './SettingRow.module.css';

/** One setting, rendered from its definition: a switch for Boolean, a number field for Integer and Decimal. */
export function SettingRow({
  setting,
  canEdit,
}: {
  readonly setting: Setting;
  readonly canEdit: boolean;
}) {
  const id = useId();
  const isDefault = sameValue(setting, setting.value, setting.defaultValue);

  return (
    <div className={styles.row}>
      <div className={styles.text}>
        <label htmlFor={`${id}-control`} className={styles.label}>
          {setting.label}
        </label>
        <p id={`${id}-description`} className={styles.description}>
          {setting.description}
        </p>
        <p className={styles.meta}>
          Default {displayValue(setting, setting.defaultValue)}
          {setting.updatedAtUtc &&
            ` · changed ${formatDateTime(setting.updatedAtUtc)}${setting.updatedBy ? ` by ${setting.updatedBy}` : ''}`}
        </p>
      </div>
      <div className={styles.control}>
        {!canEdit ? (
          <span className={styles.readOnly} id={`${id}-control`}>
            {displayValue(setting, setting.value)}
          </span>
        ) : setting.type === 'Boolean' ? (
          <BooleanControl
            setting={setting}
            id={`${id}-control`}
            describedBy={`${id}-description`}
          />
        ) : (
          <NumberControl
            setting={setting}
            id={`${id}-control`}
            describedBy={`${id}-description`}
            isDefault={isDefault}
          />
        )}
      </div>
    </div>
  );
}

function BooleanControl({
  setting,
  id,
  describedBy,
}: {
  readonly setting: Setting;
  readonly id: string;
  readonly describedBy: string;
}) {
  const update = useUpdateSetting();
  const on = setting.value.toLowerCase() === 'true';

  async function toggle(next: boolean) {
    try {
      await update.mutateAsync({ key: setting.key, value: String(next) });
      notifications.success(`${setting.label}: ${next ? 'on' : 'off'}.`);
    } catch (e) {
      notifications.error(
        errorDetail(
          e,
          `${setting.label} could not be changed. It is back to ${on ? 'on' : 'off'}.`,
        ),
      );
    }
  }

  return (
    <span className={styles.switch}>
      <input
        id={id}
        type="checkbox"
        role="switch"
        checked={on}
        disabled={update.isPending}
        aria-describedby={describedBy}
        onChange={(e) => void toggle(e.target.checked)}
      />
      <span className={styles.track} aria-hidden="true">
        <span className={styles.thumb} />
      </span>
      <span className={styles.state} aria-hidden="true">
        {on ? 'On' : 'Off'}
      </span>
    </span>
  );
}

function NumberControl({
  setting,
  id,
  describedBy,
  isDefault,
}: {
  readonly setting: Setting;
  readonly id: string;
  readonly describedBy: string;
  readonly isDefault: boolean;
}) {
  const update = useUpdateSetting();
  const [draft, setDraft] = useState(setting.value);
  const [baseline, setBaseline] = useState(setting.value);
  const [serverError, setServerError] = useState<string | null>(null);
  // The saved value changed (optimistic save, rollback or another admin): show it.
  if (baseline !== setting.value) {
    setBaseline(setting.value);
    setDraft(setting.value);
  }
  const localError = validateNumber(setting, draft);
  const changed = !sameValue(setting, draft, setting.value);
  const error = (changed && localError) || serverError;
  const errorId = `${id}-error`;

  async function save(value: string) {
    setServerError(null);
    try {
      await update.mutateAsync({ key: setting.key, value: value.trim() });
      notifications.success(`${setting.label} saved.`);
    } catch (e) {
      setServerError(
        errorDetail(e, `${setting.label} could not be saved. The saved value is shown.`),
      );
    }
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (changed && !localError) {
      void save(draft);
    }
  }

  return (
    <form className={styles.numberForm} onSubmit={submit} noValidate>
      <div className={styles.inputWrap}>
        <input
          id={id}
          type="number"
          inputMode={setting.type === 'Integer' ? 'numeric' : 'decimal'}
          step={setting.type === 'Integer' ? 1 : 'any'}
          min={setting.min ?? undefined}
          max={setting.max ?? undefined}
          value={draft}
          onChange={(e) => {
            setDraft(e.target.value);
            setServerError(null);
          }}
          aria-invalid={error ? true : undefined}
          aria-describedby={[describedBy, error ? errorId : null].filter(Boolean).join(' ')}
        />
        {setting.unit && <span className={styles.unit}>{setting.unit}</span>}
      </div>
      <div className={styles.actions}>
        <button
          type="submit"
          className="button button--small"
          disabled={!changed || Boolean(localError) || update.isPending}
        >
          {update.isPending ? 'Saving…' : 'Save'}
        </button>
        {!isDefault && (
          <button
            type="button"
            className="button button--small button--secondary"
            disabled={update.isPending}
            onClick={() => {
              setDraft(setting.defaultValue);
              void save(setting.defaultValue);
            }}
          >
            Reset to default
          </button>
        )}
      </div>
      {error && (
        <p id={errorId} className={styles.error} role="alert">
          {error}
        </p>
      )}
      {(setting.min !== null || setting.max !== null) && !error && (
        <p className={styles.range}>
          {setting.min !== null && setting.max !== null
            ? `${setting.min.toLocaleString()} to ${setting.max.toLocaleString()}`
            : setting.min !== null
              ? `At least ${setting.min.toLocaleString()}`
              : `At most ${setting.max?.toLocaleString()}`}
        </p>
      )}
    </form>
  );
}
