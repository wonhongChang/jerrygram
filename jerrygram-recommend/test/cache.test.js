import test from 'node:test';
import assert from 'node:assert/strict';

process.env.ENABLE_CACHE = 'true';
process.env.USE_REDIS_CACHE = 'true';
process.env.REDIS_URL = 'redis://redis:6379';
process.env.REDIS_PASSWORD = 'test@redis:/%';
const { APP_CONFIG } = await import('../config/app.js');
const { createRedisClient, redisClient } = await import('../config/redis.js');
const { hybridEmbeddingCache } = await import('../cache/hybridEmbeddingCache.js');

test('Redis uses separate URL and password options without interpolating the password', () => {
  const { options } = createRedisClient();
  assert.equal(options.socket.host, 'redis');
  assert.equal(options.socket.port, 6379);
  assert.equal(options.password, process.env.REDIS_PASSWORD);
  assert.equal(options.url, process.env.REDIS_URL);
});

test('invalid Redis configuration falls back without logging credentials', async t => {
  const logs = [];
  for (const method of ['log', 'warn', 'error']) {
    t.mock.method(console, method, (...args) => logs.push(args));
  }
  t.after(() => { APP_CONFIG.redis.url = process.env.REDIS_URL; });
  APP_CONFIG.redis.url = 'invalid://name:private-secret@host';
  await redisClient.connect();
  await redisClient.disconnect();
  assert.deepEqual(hybridEmbeddingCache.status(),
    { backend: 'memory', redisEnabled: true, redisReady: false });
  assert.match(JSON.stringify(logs), /memory cache/);
  assert.doesNotMatch(JSON.stringify(logs), /private-secret|test@redis/);
});

test('cache tracks Redis readiness and retains embeddings when Redis fails', async t => {
  const client = {
    isReady: true,
    setEx: async () => { throw new Error('write error'); },
    get: async () => { throw new Error('read error'); }
  };
  t.mock.method(redisClient, 'getClient', () => client);
  t.mock.method(redisClient, 'isReady', () => client.isReady);
  assert.deepEqual(hybridEmbeddingCache.status(),
    { backend: 'redis', redisEnabled: true, redisReady: true });
  await hybridEmbeddingCache.set('text', [0.5]);
  assert.deepEqual(await hybridEmbeddingCache.get('text'), [0.5]);
  client.isReady = false;
  assert.equal(hybridEmbeddingCache.status().backend, 'memory');
  assert.deepEqual(await hybridEmbeddingCache.get('text'), [0.5]);
});
