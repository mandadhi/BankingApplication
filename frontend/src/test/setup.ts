import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { authStore } from '@/core/auth';

// jsdom does not implement scrolling.
window.scrollTo = () => undefined;

// jsdom does not implement modal dialogs.
HTMLDialogElement.prototype.showModal = function () {
  this.open = true;
};
HTMLDialogElement.prototype.close = function () {
  this.open = false;
};

afterEach(() => {
  cleanup();
  authStore.signOut();
  sessionStorage.clear();
});
