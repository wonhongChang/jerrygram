import { chromium, expect } from '@playwright/test';
import { execFileSync } from 'node:child_process';
import { mkdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const frontend = fileURLToPath(new URL('../', import.meta.url));
const photos = path.join(frontend, 'scripts', 'photos');
const output = path.resolve(frontend, '../docs/assets/screenshots');
const build = path.join(frontend, 'node_modules/.cache/jerrygram-screenshots');
const baseURL = 'http://jerrygram.test';

// Compile the checked-out React UI in isolation. No port, live server or user session is needed.
execFileSync(process.execPath, ['node_modules/react-scripts/bin/react-scripts.js', 'build'], {
  cwd: frontend,
  env: {
    ...process.env,
    BUILD_PATH: build,
    PUBLIC_URL: '/',
    REACT_APP_API_URL: '/api',
    GENERATE_SOURCEMAP: 'false',
  },
  stdio: 'inherit',
});
const manifest = JSON.parse(await readFile(path.join(build, 'asset-manifest.json'), 'utf8'));
const files = new Set([...Object.values(manifest.files), '/manifest.json', '/favicon.ico', '/logo192.png']);

const now = new Date('2026-05-10T09:42:00Z');
const ago = minutes => new Date(now.getTime() - minutes * 60000).toISOString();
const photo = async name => {
  const bytes = await readFile(path.join(photos, name + '.webp'));
  return 'data:image/webp;base64,' + bytes.toString('base64');
};
const jerry = {
  id: 'user-jerry', username: 'jerry', email: 'jerry@example.com',
  profileImageUrl: await photo('ginger'), followerCount: 42, followingCount: 18,
};
const ada = { id: 'user-ada', username: 'ada', profileImageUrl: await photo('sunflower') };
const linus = { id: 'user-linus', username: 'linus', profileImageUrl: await photo('latte') };

const post = async (id, user, caption, minutes, likes, liked = false, saved = false) => ({
  id, user, caption, imageUrl: await photo(id), createdAt: ago(minutes), likes, liked, saved,
});
const posts = await Promise.all([
  post('fuji', ada, 'The clouds finally lifted. #fuji #weekend', 17, 38, true, true),
  post('shortcake', linus, 'Strawberries two ways. #cafe #weekend', 53, 24),
  post('train', jerry, 'A window seat on the coast. #enoden #weekend', 144, 31),
  post('coffee', jerry, 'Found a table in the shade. #coffee', 1482, 17),
  post('canal', ada, 'The long way home. #spring', 2633, 41),
  post('tower', jerry, 'Streetlights coming on. #tokyo', 3052, 52),
]);
const comments = [
  { id: 'c1', user: linus, content: 'Was this near Fuji Station?', createdAt: ago(12) },
  { id: 'c2', user: ada, content: 'Yes! Just a short walk from the north exit.', createdAt: ago(5) },
];
const rankings = (category, entries) => entries.map(([searchTerm, count], i) => ({
  searchTerm, count, rank: i + 1, category, lastSearched: now.toISOString(),
}));
const weekend = {
  query: '#weekend', users: [], hashtags: ['weekend'],
  posts: posts.filter(post => post.caption.includes('#weekend')),
};
const feed = { items: posts, totalCount: posts.length, page: 1, pageSize: 10 };
const responses = {
  '/api/users/me': jerry,
  '/api/users/jerry': jerry,
  '/api/posts/feed': feed,
  '/api/posts': feed,
  '/api/posts/fuji': posts[0],
  '/api/posts/fuji/comments': comments,
  '/api/explore': posts,
  '/api/search/autocomplete': { ...weekend, posts: [] },
  '/api/search': weekend,
  '/api/search/popular/trending': rankings('rising', [['weekend', 32], ['fuji', 25], ['spring', 18]]),
  '/api/search/popular': rankings('stable', [
    ['tokyo', 95], ['coffee', 82], ['weekend', 64], ['spring', 58], ['fuji', 53],
    ['cafe', 41], ['street photography', 37], ['enoden', 26], ['flowers', 18],
  ]),
};

const browser = await chromium.launch();
try {
  const page = await browser.newPage({ baseURL, serviceWorkers: 'block', timezoneId: 'UTC' });
  await page.clock.setFixedTime(now);
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  await page.route('**/*', async route => {
    const request = route.request();
    const { origin, pathname } = new URL(request.url());
    if (origin === baseURL && request.method() === 'GET') {
      if (Object.hasOwn(responses, pathname)) return route.fulfill({ json: responses[pathname] });
      const file = request.isNavigationRequest() ? '/index.html' : pathname;
      if (files.has(file)) return route.fulfill({ path: path.join(build, file.slice(1)) });
    }
    errors.push(`Unexpected request: ${request.method()} ${pathname}`);
    await route.abort();
  });

  await mkdir(output, { recursive: true });
  const capture = async (name, width, height) => {
    await page.setViewportSize({ width, height });
    await page.mouse.move(0, 0);
    await page.evaluate(async () => {
      await document.fonts.ready;
      await Promise.all(Array.from(document.images, image => image.decode()));
    });
    expect(errors).toEqual([]);
    await page.screenshot({ path: path.join(output, `jerrygram-${name}.png`), animations: 'disabled' });
  };

  await page.goto('/register');
  await expect(page.getByRole('heading', { name: 'Create account' })).toBeVisible();
  await capture('register', 1440, 1000);

  await page.addInitScript(() => localStorage.setItem('token', 'screenshot-token'));
  await page.goto('/');
  const featured = page.getByRole('article').first();
  await expect(featured.getByAltText(posts[0].caption)).toBeVisible();
  await capture('feed', 1080, 768);

  await featured.getByAltText(posts[0].caption).click();
  await expect(page.getByText(comments[1].content)).toBeVisible();
  await capture('detail', 1024, 670);

  await page.goto('/create');
  await page.locator('input[type=file]').setInputFiles(path.join(photos, 'matcha.jpg'));
  const caption = page.getByPlaceholder('Write a caption...');
  await caption.fill('A matcha break in Uji. #kyoto #matcha');
  await caption.blur();
  await expect(page.getByAltText('Preview')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Share' })).toBeEnabled();
  await capture('create', 1060, 730);

  await page.goto('/explore');
  await expect(page.locator('main img')).toHaveCount(posts.length);
  await capture('explore', 1140, 684);

  await page.goto('/jerry');
  await expect(page.getByRole('link', { name: 'Edit Profile' })).toBeVisible();
  await expect(page.locator('main a[href^="/p/"] img')).toHaveCount(3);
  await capture('profile', 1080, 620);

  await page.goto('/search');
  await expect(page.getByRole('heading', { name: 'Trending' })).toBeVisible();
  const search = page.getByPlaceholder('Users, posts, or hashtags');
  await search.fill(weekend.query);
  await page.getByRole('button', { name: weekend.query }).click();
  await expect(page.locator('main a[href^="/p/"] img')).toHaveCount(weekend.posts.length);
  await capture('search', 1080, 870);
  console.log(`Screenshots saved to ${output}`);
} finally {
  await browser.close();
}
