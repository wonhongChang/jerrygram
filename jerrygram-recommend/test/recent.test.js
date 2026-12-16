import assert from 'node:assert/strict';
import test from 'node:test';

process.env.OPENAI_API_KEY = '  ';
process.env.NODE_ENV = 'production';
process.env.ENABLE_CACHE = 'true';
process.env.USE_REDIS_CACHE = 'false';
process.env.MAX_RECOMMENDATIONS = '1';
const { getRecommendations, healthCheck } = await import('../controllers/recommendController.js');
const { openai } = await import('../config/openai.js');
const { pool } = await import('../config/database.js');
const { hybridEmbeddingCache } = await import('../cache/hybridEmbeddingCache.js');

test('without a key, only recent public candidates are fetched and no score is fabricated', async t => {
  assert.equal(openai, null);
  const fetch = t.mock.method(globalThis, 'fetch', assert.fail);
  const connect = t.mock.method(pool, 'connect', async () => ({
    query: async sql => {
      assert.match(sql, /WHERE p\."Visibility" = 0/);
      assert.match(sql, /ORDER BY p\."CreatedAt" DESC/);
      return { rows: [{ Id: 'new', Caption: 'New' }, { Id: 'old', Caption: 'Old' }] };
    },
    release() {}
  }));

  let result;
  await getRecommendations({ query: { userId: 'viewer' } }, {
    json: posts => { result = JSON.parse(JSON.stringify(posts)); }
  }, assert.fail);

  assert.equal(connect.mock.callCount(), 1);
  assert.equal(fetch.mock.callCount(), 0);
  assert.deepEqual(result.map(post => post.id), ['new']);
  assert.equal('score' in result[0], false);
});

test('explicitly disabling Redis in production keeps the memory cache working', async () => {
  await healthCheck({}, { json: health => {
    assert.equal(health.status, 'healthy');
    assert.equal(health.recommendationMode, 'recent');
    assert.deepEqual(health.cache, { backend: 'memory', redisEnabled: false, redisReady: false });
  } });

  await hybridEmbeddingCache.set('word', [1, 2]);
  assert.deepEqual(await hybridEmbeddingCache.get('word'), [1, 2]);
  await hybridEmbeddingCache.clear();
  assert.equal(await hybridEmbeddingCache.get('word'), null);
});
