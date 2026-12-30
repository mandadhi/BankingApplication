import type { KeyboardEvent } from 'react';
import { useSearchParams } from 'react-router';
import { usePermissions } from '@/core/auth';
import { errorDetail } from '@/core/http';
import { ExchangeRatesPanel, PartnerBanksPanel } from '@/modules/fund-transfer';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { SettingRow } from '../../components/SettingRow/SettingRow';
import { useSettings } from '../../hooks/useSettings';
import { SettingsPermissions } from '../../types/settings';
import styles from './SettingsPage.module.css';

type Tab = 'settings' | 'rates' | 'banks';

/** Administrator (Auditor read-only): every switch and limit of the bank, exchange rates and partner banks. */
export function SettingsPage() {
  const permissions = usePermissions();
  const canEdit = permissions.has(SettingsPermissions.manage);
  const [searchParams, setSearchParams] = useSearchParams();
  const tabs: { id: Tab; label: string }[] = [
    { id: 'settings', label: 'Bank settings' },
    { id: 'rates', label: 'Exchange rates' },
    ...(canEdit ? [{ id: 'banks' as const, label: 'Partner banks' }] : []),
  ];
  const requested = searchParams.get('tab') as Tab | null;
  const tab: Tab = tabs.some((t) => t.id === requested) ? requested! : 'settings';

  function select(next: Tab) {
    setSearchParams(next === 'settings' ? {} : { tab: next }, { replace: true });
  }

  function onKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    const index = tabs.findIndex((t) => t.id === tab);
    const delta = event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0;
    if (delta !== 0) {
      event.preventDefault();
      const next = tabs[(index + delta + tabs.length) % tabs.length];
      select(next.id);
      document.getElementById(`settings-tab-${next.id}`)?.focus();
    }
  }

  return (
    <>
      <PageHeader
        heading="Settings"
        description={
          canEdit
            ? 'Changes apply straight away for everyone and are recorded in the audit log.'
            : 'You can see these settings but not change them.'
        }
      />
      <div
        className={styles.tabs}
        role="tablist"
        aria-label="Settings sections"
        onKeyDown={onKeyDown}
      >
        {tabs.map((t) => (
          <button
            key={t.id}
            id={`settings-tab-${t.id}`}
            type="button"
            role="tab"
            aria-selected={tab === t.id}
            aria-controls={`settings-panel-${t.id}`}
            tabIndex={tab === t.id ? 0 : -1}
            className={styles.tab}
            onClick={() => select(t.id)}
          >
            {t.label}
          </button>
        ))}
      </div>
      <div
        id={`settings-panel-${tab}`}
        role="tabpanel"
        aria-labelledby={`settings-tab-${tab}`}
        className={styles.panel}
      >
        {tab === 'settings' && <SettingsGroups canEdit={canEdit} />}
        {tab === 'rates' && <ExchangeRatesPanel canEdit={canEdit} />}
        {tab === 'banks' && canEdit && <PartnerBanksPanel />}
      </div>
    </>
  );
}

function SettingsGroups({ canEdit }: { readonly canEdit: boolean }) {
  const settings = useSettings();

  if (settings.isPending) {
    return <StateMessage state="loading" message="Loading settings…" />;
  }
  if (settings.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(settings.error, 'Settings could not be loaded.')}
        onRetry={() => void settings.refetch()}
      />
    );
  }
  if (settings.data.length === 0) {
    return <StateMessage state="empty" message="There are no settings to show." />;
  }

  return (
    <div className="stack">
      {settings.data.map((group) => (
        <section key={group.category} className="card" aria-labelledby={`group-${group.category}`}>
          <h2 id={`group-${group.category}`} className={styles.groupTitle}>
            {group.category}
          </h2>
          <div>
            {group.settings.map((setting) => (
              <SettingRow key={setting.key} setting={setting} canEdit={canEdit} />
            ))}
          </div>
        </section>
      ))}
    </div>
  );
}
