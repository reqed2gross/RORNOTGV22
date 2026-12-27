import React, { useEffect, useState } from 'react';
import { X } from 'lucide-react';

interface LoginWindowModalProps {
  onAuthenticated: (login: string, remember: boolean) => void;
  onCancel?: () => void;
}

const WELCOME_SHORTCUTS = [
  { key: '1–5', text: 'Мгновенное переключение разделов' },
  { key: 'B', text: 'Включить или выключить блюр (0–100)' },
  { key: 'L / D', text: 'Лайк или скачивание выбранной карточки' },
  { key: 'F1', text: 'Полная справка по горячим клавишам' },
];

export function LoginWindowModal({ onAuthenticated, onCancel }: LoginWindowModalProps) {
  const [login, setLogin] = useState('rorno_admin');
  const [pin, setPin] = useState('2026');
  const [remember, setRemember] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape' && onCancel) {
        onCancel();
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [onCancel]);

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const trimmedLogin = login.trim();
    if (!trimmedLogin) {
      setError('Введите имя пользователя.');
      return;
    }
    if (pin.trim().length < 4) {
      setError('PIN-код должен содержать минимум 4 символа.');
      return;
    }
    setError('');
    onAuthenticated(trimmedLogin, remember);
  };

  return (
    <div
      className="relative flex w-full flex-1 items-center justify-center overflow-hidden p-4 md:p-8"
      style={{ background: '#070709' }}
      data-testid="login-window"
    >
      {/* Subtle ambient background glow harmonized with Rorno.png */}
      <div
        aria-hidden="true"
        className="rorno-halo-breathe pointer-events-none absolute top-1/2 left-1/3 h-[520px] w-[520px] -translate-x-1/2 -translate-y-1/2 rounded-full"
        style={{
          background: 'radial-gradient(circle, rgba(255, 107, 0, 0.16) 0%, rgba(255, 107, 0, 0) 68%)',
        }}
      />

      <div
        className="rorno-welcome-enter relative z-10 w-full max-w-[880px] overflow-hidden rounded-2xl border border-[#262731] bg-[#0B0B0F]"
        style={{ boxShadow: '0 32px 90px rgba(0, 0, 0, 0.72)' }}
      >
        {/* Custom 40px Title Bar */}
        <div className="flex h-10 items-center justify-between border-b border-[#1F2028] bg-[#0D0D11] pl-4">
          <div className="flex items-center gap-2.5">
            <img
              src="/assets/rorno-icon.png"
              alt="Логотип Rorno"
              className="h-5 w-5 rounded object-contain"
            />
            <span className="text-[12.5px] font-semibold text-[#F4F4F6]">Rorno</span>
            <span className="text-xs text-[#71717A]">·</span>
            <span className="text-xs text-[#8A8A94]">Добро пожаловать</span>
          </div>
          {onCancel && (
            <button
              type="button"
              onClick={onCancel}
              aria-label="Закрыть окно приветствия"
              className="flex h-10 w-10 cursor-pointer items-center justify-center text-[#A1A1AA] transition-colors hover:bg-[#E11D48] hover:text-white"
            >
              <X className="h-3.5 w-3.5" />
            </button>
          )}
        </div>

        {/* Two-column Welcome + Sign-in */}
        <div className="grid grid-cols-1 md:grid-cols-[1.12fr_1fr]">
          {/* Left brand showcase */}
          <section className="relative flex flex-col justify-center overflow-hidden border-b border-[#1F2028] bg-[#050507] p-8 md:border-r md:border-b-0 md:p-10">
            <div
              aria-hidden="true"
              className="pointer-events-none absolute -top-16 -left-10 h-64 w-64 rounded-full"
              style={{
                background: 'radial-gradient(circle, rgba(255, 107, 0, 0.22) 0%, rgba(255, 107, 0, 0) 70%)',
              }}
            />

            <div className="relative z-10">
              <div
                className="rorno-logo-float inline-flex h-[108px] w-[108px] items-center justify-center overflow-hidden rounded-[24px] border border-[#2E2219] bg-black p-2"
                style={{ boxShadow: '0 18px 46px rgba(255, 107, 0, 0.16)' }}
              >
                <img
                  src="/assets/rorno-icon.png"
                  alt="Rorno"
                  className="h-full w-full object-contain"
                />
              </div>

              <h1
                className="mt-7 text-[28px] leading-[1.18] font-bold tracking-tight text-[#F4F4F6]"
                style={{ textWrap: 'balance' }}
              >
                Добро пожаловать в Rorno
              </h1>
              <p className="mt-3 max-w-[36ch] text-[13.5px] leading-relaxed text-[#A1A1AA]">
                Настольная медиа-библиотека с плавными анимациями, управлением с клавиатуры, гибким блюром 0–100 и защитой ключей через DPAPI.
              </p>

              <div className="mt-7 space-y-2.5">
                {WELCOME_SHORTCUTS.map((item) => (
                  <div key={item.key} className="flex items-center gap-3">
                    <kbd className="font-mono-tabular inline-flex min-w-[54px] items-center justify-center rounded-[5px] border border-[#2B2420] bg-[#141110] px-2 py-0.5 text-[11px] font-semibold text-[#FF8533]">
                      {item.key}
                    </kbd>
                    <span className="text-[12.5px] text-[#D4D4D8]">{item.text}</span>
                  </div>
                ))}
              </div>
            </div>
          </section>

          {/* Right sign-in form */}
          <form
            onSubmit={handleSubmit}
            className="flex flex-col justify-center bg-[#101116] p-8 md:p-10"
          >
            <h2 className="text-[20px] font-bold tracking-tight text-[#F4F4F6]">
              Локальный профиль
            </h2>
            <p className="mt-1.5 text-[12.5px] leading-relaxed text-[#A1A1AA]">
              Войдите, чтобы открыть избранное, историю и настройки.
            </p>

            <div className="mt-6 space-y-4">
              <div>
                <label
                  htmlFor="login-box"
                  className="mb-1.5 block text-[10.5px] font-semibold uppercase tracking-[0.06em] text-[#A1A1AA]"
                >
                  Логин
                </label>
                <input
                  id="login-box"
                  name="LoginBox"
                  type="text"
                  value={login}
                  onChange={(e) => setLogin(e.target.value)}
                  autoComplete="username"
                  className="h-10 w-full rounded-[7px] border border-[#2E303B] bg-[#171820] px-3 text-[13px] text-[#F4F4F6] outline-none transition-colors focus:border-[#FF6B00]"
                />
              </div>

              <div>
                <label
                  htmlFor="pin-box"
                  className="mb-1.5 block text-[10.5px] font-semibold uppercase tracking-[0.06em] text-[#A1A1AA]"
                >
                  PIN-код
                </label>
                <input
                  id="pin-box"
                  name="PinBox"
                  type="password"
                  value={pin}
                  onChange={(e) => setPin(e.target.value)}
                  autoComplete="current-password"
                  className="h-10 w-full rounded-[7px] border border-[#2E303B] bg-[#171820] px-3 text-[13px] text-[#F4F4F6] outline-none transition-colors focus:border-[#FF6B00]"
                />
              </div>

              <label className="flex cursor-pointer items-center gap-2.5 pt-1 text-[12.5px] text-[#D4D4D8] select-none">
                <input
                  id="remember-check"
                  name="RememberCheck"
                  type="checkbox"
                  checked={remember}
                  onChange={(e) => setRemember(e.target.checked)}
                  className="h-4 w-4 accent-[#FF6B00]"
                />
                <span>Запомнить сессию на этом ПК</span>
              </label>
            </div>

            {error && (
              <p role="alert" className="mt-3 text-xs font-medium text-[#FB7185]">
                {error}
              </p>
            )}

            <button
              type="submit"
              className="mt-6 h-[42px] w-full cursor-pointer rounded-[7px] bg-[#FF6B00] text-[13.5px] font-bold text-[#0A0A0C] transition-all hover:bg-[#FF8533] active:scale-[0.985] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#FF6B00]"
            >
              Войти в Rorno
            </button>

            <p className="mt-4 text-center text-[11px] text-[#71717A]">
              Enter — подтвердить вход · Esc — закрыть
            </p>
          </form>
        </div>
      </div>
    </div>
  );
}
