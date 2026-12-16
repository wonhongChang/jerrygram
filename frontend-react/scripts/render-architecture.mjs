// Use the app's installed Simple Icons. The output has no external fonts or assets.
import { writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';

const icons = createRequire(import.meta.url)('react-icons/si');
const colors = {
  React: '#087c9f', Dotnet: '#6536c3', Nodedotjs: '#24834a', Redis: '#d53735',
  Microsoftazure: '#0078d4', Postgresql: '#336791', Elasticsearch: '#007e82',
  Openai: '#11745f', Apachekafka: '#202633', Logstash: '#a16207',
};
const ink = '#182338', muted = '#475670', blue = '#2856bd', green = '#087959', amber = '#975911';
const sheet = new URL('../../docs/assets/', import.meta.url);

function icon(name, x, y, size) {
  const logo = renderToStaticMarkup(createElement(icons['Si' + name], { size, color: colors[name] }));
  return `<g transform="translate(${x} ${y})">${logo}</g>`;
}

function box(x, y, w, h, fill = '#fff', stroke = '#cbd5e1', r = 12) {
  return `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="${fill}" stroke="${stroke}" stroke-width="1.5"/>`;
}

function text(x, y, value, size = 18, color = muted, weight = 400, anchor = 'middle') {
  return `<text x="${x}" y="${y}" text-anchor="${anchor}" font-size="${size}" font-weight="${weight}" fill="${color}">${value}</text>`;
}

function edge(d, color = blue, dashed = false, arrow = true) {
  const head = arrow ? ` marker-end="url(#a${color.slice(1)})"` : '';
  return `<path d="${d}" stroke="${color}" stroke-width="2.6" stroke-linejoin="round" fill="none"${dashed ? ' stroke-dasharray="7 6"' : ''}${head}/>`;
}

function render(name, number, title, description, items) {
  const arrows = [blue, green, amber].map(color =>
    `<marker id="a${color.slice(1)}" markerUnits="userSpaceOnUse" refX="10" refY="5" markerWidth="10" markerHeight="10" orient="auto"><path d="M0 0L10 5L0 10Z" fill="${color}"/></marker>`);
  writeFileSync(new URL(name + '.svg', sheet), [
    '<svg xmlns="http://www.w3.org/2000/svg" width="1120" height="502" viewBox="0 0 1120 502" font-family="Arial, Helvetica, sans-serif" role="img" aria-labelledby="title desc">',
    `<title id="title">Jerrygram: ${title}</title><desc id="desc">${description}</desc>`,
    '<defs>', ...arrows, '</defs>',
    box(1, 1, 1118, 500, '#f7f9fc', '#dce3eb', 18),
    box(32, 24, 48, 38, ink, ink, 8), text(56, 50, number, 20, '#fff', 700),
    text(96, 53, title, 29, ink, 700, 'start'),
    text(1088, 51, 'Jerrygram', 22, ink, 700, 'end'),
    edge('M32 85H1088', '#e1e7f0', false, false),
    ...items, '</svg>', '',
  ].join('\n'));
}

// Photo requests run left to right. Both services use the same database and Redis.
function service(x, w, logo, title, detail, bg, outline) {
  return [
    box(x, 116, w, 104, bg, outline),
    icon(logo, x + 19, 145, 46),
    text(x + 81, 163, title, 23, ink, 700, 'start'),
    text(x + 81, 191, detail, 18, muted, 400, 'start'),
  ].join('\n');
}

function store(x, w, logo, title, first, second) {
  const mid = x + w / 2;
  return [
    box(x, 305, w, 165),
    icon(logo, mid - 21, 321, 42),
    text(mid, 393, title, 21, ink, 700),
    text(mid, 422, first),
    text(mid, 446, second),
  ].join('\n');
}

render('photo-app', '01', 'Photos, feeds &amp; discovery',
  'React calls ASP.NET Core. The API uses Blob Storage, Elasticsearch, PostgreSQL and Redis. The Node.js recommender shares PostgreSQL and Redis and can call OpenAI.', [
    service(32, 248, 'React', 'React', 'Web app', '#e9f7ff', '#91cce8'),
    service(386, 300, 'Dotnet', 'ASP.NET Core', 'Posts, feed, search', '#f2eeff', '#baabec'),
    service(830, 258, 'Nodedotjs', 'Node.js', 'Recommendations', '#e9f8ef', '#90c9aa'),
    edge('M280 168H385'), text(333, 153, 'HTTP', 17, blue, 700),
    edge('M686 168H829', green), text(758, 153, 'Explore', 17, green, 700),

    edge('M536 220V262H141Q129 262 129 274V304'),
    edge('M350 262V304'),
    edge('M536 262H571Q583 262 583 274V304'),
    edge('M959 220V262H770Q758 262 758 274V304', green),
    edge('M959 262H972Q984 262 984 274V304', green),

    store(32, 194, 'Microsoftazure', 'Azure Blob', 'Photos &amp; avatars', 'Local: Azurite'),
    store(242, 216, 'Elasticsearch', 'Elasticsearch', 'Caption &amp; user', 'search indexes'),
    box(474, 305, 390, 165),
    icon('Postgresql', 495, 325, 42),
    text(554, 342, 'PostgreSQL', 21, ink, 700, 'start'),
    text(554, 367, 'Posts, users, likes &amp; follows', 18, muted, 400, 'start'),
    edge('M495 388H843', '#e1e7f0', false, false),
    icon('Redis', 495, 409, 42),
    text(554, 425, 'Redis', 21, ink, 700, 'start'),
    text(554, 450, 'API &amp; embedding caches', 18, muted, 400, 'start'),
    store(880, 208, 'Openai', 'OpenAI', 'Caption vectors', 'Optional'),
  ]);

// These arrows track event and result data, not the direction of HTTP requests.
function step(x, y, logo, title, detail, bg, outline) {
  const mid = x + 110;
  return [
    box(x, y, 220, 138, bg, outline),
    icon(logo, mid - 20, y + 17, 40),
    text(mid, y + 88, title, 21, ink, 700),
    text(mid, y + 115, detail),
  ].join('\n');
}

render('search-events', '02', 'Search trends &amp; event history',
  'Kafka delivers searches to a .NET worker and all three topics to Logstash. The API reads Redis first and falls back to Elasticsearch. React refreshes the results every ten seconds.', [
    step(32, 116, 'Dotnet', 'Web API', 'Publish events', '#f2eeff', '#baabec'),
    step(32, 332, 'Apachekafka', 'Apache Kafka', 'Posts, users, search'),
    step(314, 116, 'Dotnet', 'Trend worker', 'Search events only'),
    step(314, 332, 'Logstash', 'Logstash', 'All three topics'),
    step(596, 116, 'Redis', 'Redis', 'Counts by time', '#e9f8ef', '#90c9aa'),
    step(596, 332, 'Elasticsearch', 'Elasticsearch', 'Event history', '#fff6e6', '#e4bc78'),
    step(868, 116, 'Dotnet', 'Trends API', 'Popular &amp; trending', '#f2eeff', '#baabec'),
    step(868, 332, 'React', 'Search page', '10 s refresh', '#e9f7ff', '#91cce8'),
    edge('M142 254V331'),
    edge('M252 401H313'),
    edge('M283 401V197Q283 185 295 185H313', green),
    edge('M534 185H595', green),
    edge('M534 401H595'),
    edge('M816 185H867', green),
    edge('M706 332V305Q706 293 718 293H888Q900 293 900 281V255', amber, true),
    text(803, 284, 'Fallback', 17, amber, 700),
    edge('M978 254V331'),
  ]);
