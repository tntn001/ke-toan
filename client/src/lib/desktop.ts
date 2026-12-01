/** Bản Windows (Tauri): mở liên kết ngoài bằng trình duyệt mặc định thay vì trong cửa sổ ứng dụng. */
export const isDesktop = () => typeof window !== 'undefined' && '__TAURI_INTERNALS__' in window;

export function installExternalLinkHandler() {
  if (!isDesktop()) return;
  document.addEventListener('click', (e) => {
    const a = (e.target as HTMLElement | null)?.closest?.('a');
    if (!a || !/^https?:\/\//i.test(a.href) || a.origin === window.location.origin) return;
    e.preventDefault();
    void import('@tauri-apps/plugin-opener').then((m) => m.openUrl(a.href));
  });
}
