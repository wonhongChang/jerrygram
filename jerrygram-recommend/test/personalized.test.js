import assert from 'node:assert/strict';
import test from 'node:test';

process.env.OPENAI_API_KEY = 'test-only';
process.env.NODE_ENV = 'production';
process.env.ENABLE_CACHE = 'false';
process.env.USE_REDIS_CACHE = 'true';
const { getRecommendations, healthCheck } = await import('../controllers/recommendController.js');
const { openai } = await import('../config/openai.js');
const { pool } = await import('../config/database.js');

async function recommendations(t, likes) {
  const candidates = [{ Id: 'new', Caption: 'A' }, { Id: 'old', Caption: 'B' }];
  t.mock.method(pool, 'connect', async () => ({
    query: async sql => ({ rows: sql.includes('FROM "PostLikes"') ? likes : candidates }),
    release() {}
  }));
  let result;
  await getRecommendations({ query: { userId: 'viewer', limit: '2' } }, {
    json: posts => { result = JSON.parse(JSON.stringify(posts)); }
  }, assert.fail);
  return result;
}

test('a configured key does not trigger embeddings for a user without liked captions', async t => {
  const create = t.mock.method(openai.embeddings, 'create', assert.fail);
  const posts = await recommendations(t, []);
  assert.equal(create.mock.callCount(), 0);
  assert.deepEqual(posts.map(post => post.id), ['new', 'old']);
  assert.equal('score' in posts[0], false);
});

test('liked captions are embedded together and posts are ranked by cosine similarity', async t => {
  const vectors = { 'one. two': [1, 0], A: [3, 4], B: [4, 3] };
  const create = t.mock.method(openai.embeddings, 'create', async ({ input }) =>
    ({ data: [{ embedding: vectors[input] }] }));

  const posts = await recommendations(t, [{ Caption: 'one' }, { Caption: 'two' }]);
  assert.deepEqual(posts.map(post => [post.id, post.score]), [['old', 0.8], ['new', 0.6]]);
  assert.equal(create.mock.callCount(), 3);

  await healthCheck({}, { json: health => {
    assert.equal(health.recommendationMode, 'personalized');
    assert.deepEqual(health.cache, { backend: 'disabled', redisEnabled: false, redisReady: false });
  } });
});
