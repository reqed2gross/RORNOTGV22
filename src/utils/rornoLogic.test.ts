import test from 'node:test';
import assert from 'node:assert/strict';
import {
  HOME_VIEW_MODE_OPTIONS,
  TAG_SUGGESTIONS,
  addSearchHistoryItem,
  blurStrengthToCssPx,
  buildCardMetaChips,
  clampBlurStrength,
  computeEffectiveBlur,
  computeNextGridIndex,
  computeStatusText,
  filterPostsByQuery,
  getAdjacentViewerIndex,
  getFeedContainerClass,
  getGridColumnsForViewMode,
  getSearchDropdownItems,
  normalizeHomeViewMode,
  normalizeSmartQuery,
  removeSearchHistoryItem,
} from './rornoLogic';
import type { CardFieldConfig, MediaPost } from '../types/rorno';

const mockPosts: MediaPost[] = [
  {
    id: 1001,
    title: 'Tokyo Rain',
    owner: 'kuro_frame',
    tags: 'tokyo night rain',
    previewUrl: '/img/1.jpg',
    rating: 'general',
    width: 1920,
    height: 1080,
    score: 99,
    isVideo: false,
    isLiked: true,
    isDownloaded: false,
    statusText: 'В избранном',
    createdAtText: '2026-12-01',
    fileSizeMb: 2.5,
    localPath: 'C:\\Rorno\\1001.jpg',
  },
  {
    id: 2002,
    title: 'Synth Clip',
    owner: 'sound_craft',
    tags: 'audio synth macro',
    previewUrl: '/img/2.jpg',
    rating: 'general',
    width: 1280,
    height: 720,
    score: 42,
    isVideo: true,
    isLiked: false,
    isDownloaded: true,
    statusText: 'Скачано',
    createdAtText: '2026-12-02',
    fileSizeMb: 12.1,
    localPath: 'C:\\Rorno\\2002.mp4',
  },
];

test('filterPostsByQuery filters by media type, tag, owner, id, and localPath', () => {
  assert.equal(filterPostsByQuery(mockPosts, '', 'all').length, 2);
  assert.equal(filterPostsByQuery(mockPosts, '', 'photo')[0].id, 1001);
  assert.equal(filterPostsByQuery(mockPosts, '', 'video')[0].id, 2002);
  assert.equal(filterPostsByQuery(mockPosts, 'kuro', 'all')[0].id, 1001);
  assert.equal(filterPostsByQuery(mockPosts, '2002', 'all')[0].owner, 'sound_craft');
  assert.equal(filterPostsByQuery(mockPosts, '2002.mp4', 'all', true).length, 1);
  assert.equal(filterPostsByQuery(mockPosts, '2002.mp4', 'all', false).length, 0);
});

test('buildCardMetaChips honors enabled flags and custom fields', () => {
  const fields: CardFieldConfig[] = [
    { id: '1', key: 'owner', label: 'Автор', isEnabled: true, customValue: '' },
    { id: '2', key: 'resolution', label: 'Размер', isEnabled: false, customValue: '' },
    { id: '3', key: 'custom', label: 'Камера', isEnabled: true, customValue: 'Leica M11' },
  ];
  const chips = buildCardMetaChips(mockPosts[0], fields);
  assert.equal(chips.length, 2);
  assert.deepEqual(chips[0], { id: '1', label: 'Автор', value: 'kuro_frame' });
  assert.deepEqual(chips[1], { id: '3', label: 'Камера', value: 'Leica M11' });
});

test('computeEffectiveBlur respects master toggle, hover, perf mode, and 0..100 scale', () => {
  assert.equal(clampBlurStrength(-10), 0);
  assert.equal(clampBlurStrength(140), 100);
  assert.equal(blurStrengthToCssPx(0), 0);
  assert.equal(blurStrengthToCssPx(50), 20);
  assert.equal(blurStrengthToCssPx(100), 40);
  assert.equal(computeEffectiveBlur(false, true, true, true, 50, false, false), 20);
  assert.equal(computeEffectiveBlur(false, false, true, true, 50, false, false), 0);
  assert.equal(computeEffectiveBlur(false, true, true, true, 50, false, true), 0);
  assert.equal(computeEffectiveBlur(false, true, true, true, 50, true, false), 0);
  assert.equal(computeEffectiveBlur(true, true, true, false, 80, false, false), 0);
});

test('computeNextGridIndex navigates safely inside grid bounds', () => {
  assert.equal(computeNextGridIndex(-1, 6, 3, 'right'), 0);
  assert.equal(computeNextGridIndex(0, 6, 3, 'right'), 1);
  assert.equal(computeNextGridIndex(0, 6, 3, 'left'), 0);
  assert.equal(computeNextGridIndex(1, 6, 3, 'down'), 4);
  assert.equal(computeNextGridIndex(4, 6, 3, 'up'), 1);
  assert.equal(computeNextGridIndex(5, 6, 3, 'right'), 5);
  assert.equal(computeNextGridIndex(0, 0, 3, 'right'), -1);
});

test('computeStatusText prioritizes liked then downloaded then ready', () => {
  assert.equal(computeStatusText({ isLiked: true, isDownloaded: true }), 'В избранном');
  assert.equal(computeStatusText({ isLiked: false, isDownloaded: true }), 'Скачано');
  assert.equal(computeStatusText({ isLiked: false, isDownloaded: false }), 'Готово');
});

test('normalizeHomeViewMode validates saved modes and falls back to grid', () => {
  assert.equal(normalizeHomeViewMode('tiles'), 'tiles');
  assert.equal(normalizeHomeViewMode('compact'), 'compact');
  assert.equal(normalizeHomeViewMode('list'), 'list');
  assert.equal(normalizeHomeViewMode('grid'), 'grid');
  assert.equal(normalizeHomeViewMode('unknown'), 'grid');
  assert.equal(normalizeHomeViewMode(null), 'grid');
  assert.equal(HOME_VIEW_MODE_OPTIONS.length, 4);
});

test('getAdjacentViewerIndex wraps around safely across gallery items', () => {
  assert.equal(getAdjacentViewerIndex(0, 6, -1), 5);
  assert.equal(getAdjacentViewerIndex(5, 6, 1), 0);
  assert.equal(getAdjacentViewerIndex(2, 6, 1), 3);
  assert.equal(getAdjacentViewerIndex(2, 6, -1), 1);
  assert.equal(getAdjacentViewerIndex(0, 1, 1), 0);
  assert.equal(getAdjacentViewerIndex(0, 0, 1), -1);
});

test('getGridColumnsForViewMode and getFeedContainerClass match layout modes', () => {
  assert.equal(getGridColumnsForViewMode('list', 1440), 1);
  assert.equal(getGridColumnsForViewMode('grid', 1440), 3);
  assert.equal(getGridColumnsForViewMode('compact', 1440), 4);
  assert.equal(getGridColumnsForViewMode('tiles', 1440), 5);
  assert.match(getFeedContainerClass('tiles'), /grid-cols-2/);
  assert.match(getFeedContainerClass('list'), /flex-col/);
});

test('smart search normalizes Russian aliases and multi-token queries', () => {
  assert.equal(normalizeSmartQuery('  Кот, девушка  '), 'cat 1girl');
  assert.equal(normalizeSmartQuery('анимация animated'), 'animated');
  assert.equal(normalizeSmartQuery('токио ночь'), 'tokyo night');
  assert.equal(filterPostsByQuery(mockPosts, 'токио ночь', 'all').length, 1);
  assert.equal(filterPostsByQuery(mockPosts, 'токио ночь', 'all')[0].id, 1001);
  assert.equal(filterPostsByQuery(mockPosts, 'анимация', 'all')[0].id, 2002);
});

test('search history helpers deduplicate, cap, and remove items cleanly', () => {
  const step1 = addSearchHistoryItem(['tokyo', 'nordic'], 'cat', 3);
  assert.deepEqual(step1, ['cat', 'tokyo', 'nordic']);
  const step2 = addSearchHistoryItem(step1, 'TOKYO', 3);
  assert.deepEqual(step2, ['TOKYO', 'cat', 'nordic']);
  const step3 = addSearchHistoryItem(step2, '1girl', 3);
  assert.deepEqual(step3, ['1girl', 'TOKYO', 'cat']);
  assert.deepEqual(addSearchHistoryItem(step3, '   ', 3), step3);
  assert.deepEqual(removeSearchHistoryItem(step3, 'tokyo'), ['1girl', 'cat']);
});

test('getSearchDropdownItems returns required tag suggestions and filters matches', () => {
  assert.equal(TAG_SUGGESTIONS.includes('1girl'), true);
  assert.equal(TAG_SUGGESTIONS.includes('cat'), true);
  assert.equal(TAG_SUGGESTIONS.includes('animated'), true);

  const initial = getSearchDropdownItems('', ['tokyo', 'nordic']);
  assert.deepEqual(initial.history, ['tokyo', 'nordic']);
  assert.equal(initial.suggestions.some((s) => s.tag === '1girl'), true);
  assert.equal(initial.suggestions.some((s) => s.tag === 'cat'), true);
  assert.equal(initial.suggestions.some((s) => s.tag === 'animated'), true);

  const ruMatch = getSearchDropdownItems('кот', ['tokyo']);
  assert.equal(ruMatch.history.length, 0);
  assert.equal(ruMatch.suggestions[0].tag, 'cat');
  assert.equal(ruMatch.suggestions[0].matchedAlias, 'кот');

  const partial = getSearchDropdownItems('anim', ['tokyo']);
  assert.equal(partial.suggestions.some((s) => s.tag === 'animated'), true);
});
