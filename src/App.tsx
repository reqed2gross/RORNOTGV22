/**
 * @license
 * SPDX-License-Identifier: Apache-2.0
 */

import { useEffect, useState } from 'react';
import { Download } from 'lucide-react';
import type {
  AnimationSpeedMs,
  AppTabId,
  CardFieldConfig,
  HomeViewMode,
  MediaPost,
  StudioMode,
  ThemeId,
} from './types/rorno';
import { AVAILABLE_FONTS, getThemePalette } from './utils/rornoThemes';
import { DEFAULT_CARD_FIELDS, SAMPLE_POSTS } from './utils/rornoData';
import { normalizeHomeViewMode } from './utils/rornoLogic';
import { LoginWindowModal } from './components/LoginWindowModal';
import { DesktopSimulator } from './components/DesktopSimulator';
import { SourceExplorer } from './components/SourceExplorer';
import { BuildGuidePanel } from './components/BuildGuidePanel';

export default function App() {
  const [studioMode, setStudioMode] = useState<StudioMode>('preview');
  const [isAuthenticated, setIsAuthenticated] = useState<boolean>(() => {
    if (typeof window === 'undefined') return false;
    return new URLSearchParams(window.location.search).get('autostart') === '1';
  });

  const [activeTab, setActiveTab] = useState<AppTabId>('TabHome');
  const [themeId, setThemeId] = useState<ThemeId>('oled');
  const [appFont, setAppFont] = useState<string>(AVAILABLE_FONTS[0].css);
  const [cornerRadius, setCornerRadius] = useState<number>(10);
  const [performanceMode, setPerformanceMode] = useState<boolean>(false);
  const [animationSpeed, setAnimationSpeed] = useState<AnimationSpeedMs>(350);
  const [blurEnabled, setBlurEnabled] = useState<boolean>(true);
  const [blurPhotos, setBlurPhotos] = useState<boolean>(true);
  const [blurVideos, setBlurVideos] = useState<boolean>(true);
  const [blurStrength, setBlurStrength] = useState<number>(25);
  const [cardFields, setCardFields] = useState<CardFieldConfig[]>(DEFAULT_CARD_FIELDS);
  const [posts, setPosts] = useState<MediaPost[]>(SAMPLE_POSTS);
  const [homeViewMode, setHomeViewMode] = useState<HomeViewMode>(() => {
    if (typeof window === 'undefined') return 'grid';
    try {
      return normalizeHomeViewMode(window.localStorage.getItem('rorno_home_view_mode'));
    } catch {
      return 'grid';
    }
  });

  useEffect(() => {
    try {
      window.localStorage.setItem('rorno_home_view_mode', homeViewMode);
    } catch {
      // Ignore storage errors inside restricted iframes
    }
  }, [homeViewMode]);

  useEffect(() => {
    const palette = getThemePalette(themeId);
    const root = document.documentElement;
    for (const [key, value] of Object.entries(palette.vars)) {
      root.style.setProperty(key, value);
    }
    root.style.setProperty('--r-radius', `${cornerRadius}px`);
    root.style.setProperty('--r-radius-inner', `${Math.max(0, cornerRadius - 3)}px`);
    root.style.setProperty('--r-font', appFont);
    root.style.setProperty('--r-anim-ms', `${performanceMode ? 0 : animationSpeed}ms`);
  }, [themeId, cornerRadius, appFont, performanceMode, animationSpeed]);

  return (
    <div
      className="flex min-h-screen flex-col"
      style={{ background: 'var(--r-window)', color: 'var(--r-text)' }}
    >
      {/* Clean 3-zone Top Bar Contract */}
      <header
        className="sticky top-0 z-30 flex h-14 shrink-0 items-center justify-between gap-4 border-b px-4 md:gap-8 md:px-6"
        style={{
          background: 'var(--r-sidebar)',
          borderColor: 'var(--r-border)',
        }}
      >
        <a
          href="#top"
          onClick={(e) => {
            e.preventDefault();
            setStudioMode('preview');
          }}
          className="inline-flex items-center gap-2 text-lg font-bold tracking-tight whitespace-nowrap shrink-0"
          style={{ color: 'var(--r-text)' }}
        >
          <img
            src="/assets/rorno-icon.png"
            alt="Rorno"
            className="h-6 w-6 rounded object-contain"
          />
          <span>Rorno</span>
        </a>

        <nav className="flex items-center gap-4 text-[13px] font-medium md:gap-6">
          {(
            [
              { id: 'preview', label: 'Предпросмотр' },
              { id: 'code', label: 'Исходники' },
              { id: 'build', label: 'Сборка' },
            ] as const
          ).map((item) => {
            const active = studioMode === item.id;
            return (
              <button
                key={item.id}
                type="button"
                onClick={() => setStudioMode(item.id)}
                className="relative cursor-pointer py-1 whitespace-nowrap shrink-0 transition-colors"
                style={{
                  color: active ? 'var(--r-text)' : 'var(--r-text-secondary)',
                }}
              >
                {item.label}
                {active && (
                  <span
                    className="absolute inset-x-0 -bottom-[14px] h-[2px]"
                    style={{ background: 'var(--r-accent)' }}
                  />
                )}
              </button>
            );
          })}
        </nav>

        <div className="shrink-0">
          <a
            href="/api/wpf/download"
            className="inline-flex h-9 items-center gap-1.5 px-3.5 text-xs font-semibold whitespace-nowrap shrink-0 transition-all hover:opacity-90 active:scale-[0.98]"
            style={{
              background: 'var(--r-accent)',
              color: 'var(--r-accent-text)',
              borderRadius: 'var(--r-radius-inner)',
            }}
          >
            <Download className="h-3.5 w-3.5" />
            <span>Скачать ZIP</span>
          </a>
        </div>
      </header>

      <div className="flex flex-1 flex-col">
        {studioMode === 'preview' &&
          (!isAuthenticated ? (
            <LoginWindowModal
              onAuthenticated={() => {
                setIsAuthenticated(true);
                setActiveTab('TabHome');
              }}
            />
          ) : (
            <DesktopSimulator
              activeTab={activeTab}
              onTabChange={setActiveTab}
              themeId={themeId}
              onThemeChange={setThemeId}
              appFont={appFont}
              onFontChange={setAppFont}
              cornerRadius={cornerRadius}
              onCornerRadiusChange={setCornerRadius}
              performanceMode={performanceMode}
              onPerformanceModeChange={setPerformanceMode}
              animationSpeed={animationSpeed}
              onAnimationSpeedChange={setAnimationSpeed}
              blurEnabled={blurEnabled}
              onBlurEnabledChange={setBlurEnabled}
              blurPhotos={blurPhotos}
              onBlurPhotosChange={setBlurPhotos}
              blurVideos={blurVideos}
              onBlurVideosChange={setBlurVideos}
              blurStrength={blurStrength}
              onBlurStrengthChange={setBlurStrength}
              cardFields={cardFields}
              onCardFieldsChange={setCardFields}
              homeViewMode={homeViewMode}
              onHomeViewModeChange={setHomeViewMode}
              posts={posts}
              onPostsChange={setPosts}
              onLockSession={() => setIsAuthenticated(false)}
            />
          ))}

        {studioMode === 'code' && <SourceExplorer />}
        {studioMode === 'build' && <BuildGuidePanel />}
      </div>
    </div>
  );
}
