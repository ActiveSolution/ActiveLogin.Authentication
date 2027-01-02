// The fixed rules around the acceptance review (.github/workflows/acceptance.md). There is no AI here.
// Workflows must load this file from main, never from the pull request that is reviewed.
'use strict';

const { createHash } = require('node:crypto');

const REQUIREMENT_START = '<!-- intake:requirement:start -->';
const REQUIREMENT_END = '<!-- intake:requirement:end -->';
const DESIGN = '<!-- design:proposal -->';
const VERDICT = '<!-- acceptance:verdict ';
const BOT = 'github-actions[bot]';
const LATER = 'not in this pull request';
// The worst result first. The first one that any criterion has is the result of the whole review.
const RESULTS = ['not met', 'needs a person', 'pass'];

const hash = text => createHash('sha256').update(text).digest('hex');

/** The text without HTML comments, also when removing one leaves another behind. */
function removeComments(text) {
  let previous;
  do {
    previous = text;
    text = text.replace(/<!--[\s\S]*?(?:-->|$)/g, '');
  } while (text !== previous);
  return text;
}

/** The requirement at the top of an issue, its criteria, and a fingerprint of the text. */
function readRequirement(body) {
  const text = (body ?? '').replace(/\r\n/g, '\n').trimStart();
  const end = text.indexOf(REQUIREMENT_END);
  if (!text.startsWith(REQUIREMENT_START) || end < 0) return null;
  const requirement = text.slice(REQUIREMENT_START.length, end).trim();
  const criteria = [...requirement.matchAll(/^\s*[-*] \[[ xX]\] \*\*(AC\d+)\*\*/gm)].map(match => match[1]);
  if (criteria.length === 0 || new Set(criteria).size !== criteria.length) return null;
  // Ticking a box does not change what was approved.
  const fingerprint = hash(requirement.replace(/^(\s*[-*] \[)[xX]\]/gm, '$1 ]'));
  return { requirement, criteria, fingerprint };
}

/**
 * Finds what a pull request must be reviewed against.
 * Returns { reason } if it cannot be reviewed. The version changes when anything that the agent reads does.
 */
async function findReview(github, repo, pull_number) {
  const { data: pull } = await github.rest.pulls.get({ ...repo, pull_number });

  const { repository } = await github.graphql(
    `query($owner: String!, $repo: String!, $number: Int!) {
      repository(owner: $owner, name: $repo) {
        pullRequest(number: $number) { closingIssuesReferences(first: 10) { nodes { number repository { nameWithOwner } } } }
      }
    }`, { ...repo, number: pull_number });
  const closes = repository.pullRequest.closingIssuesReferences.nodes
    .filter(node => node.repository.nameWithOwner.toLowerCase() === `${repo.owner}/${repo.repo}`.toLowerCase())
    .map(node => node.number);
  // GitHub does not count "Part of #" as a link. Comments in the text come from the template, so they do not count.
  const visible = removeComments(pull.body ?? '');
  const partOf = [...visible.matchAll(/\bPart of #(\d+)\b/gi)].map(match => Number(match[1]));
  const issues = [...new Set([...closes, ...partOf])];
  if (issues.length === 0) return { reason: 'The description does not name an issue. Write `Fixes #` or `Part of #` with its number.' };
  if (issues.length > 1) return { reason: `The pull request names more than one issue (${issues.map(number => `#${number}`).join(', ')}). It must build exactly one.` };

  const issue_number = issues[0];
  const { data: issue } = await github.rest.issues.get({ ...repo, issue_number });
  const labels = issue.labels.map(label => (typeof label === 'string' ? label : label.name));
  if (issue.pull_request) return { reason: `#${issue_number} is a pull request and not an issue.` };
  if (!labels.includes('gate/ready-approved')) return { reason: `The requirement on #${issue_number} is not approved. It needs the label \`gate/ready-approved\`.` };
  const found = readRequirement(issue.body);
  if (!found) return { reason: `#${issue_number} has no requirement with numbered criteria at the top.` };

  const partial = !closes.includes(issue_number);
  const design = await findDesign(github, repo, issue_number, labels);
  const version = hash(JSON.stringify([pull.head.sha, pull.base.ref, pull.title, pull.body, issue_number, partial, found.fingerprint, design]));
  return { ...found, pull, issue: issue_number, partial, design, version };
}

/** The approved design, from the issue or else from its parent. Empty if there is none, or if it was changed after the approval. */
async function findDesign(github, repo, issue_number, labels) {
  const APPROVED = 'gate/design-approved';
  let number = issue_number;
  if (!labels.includes(APPROVED)) {
    const parent = await github.request('GET /repos/{owner}/{repo}/issues/{issue_number}/parent', { ...repo, issue_number })
      .then(response => response.data, error => { if (error.status === 404) return null; throw error; });
    if (!parent?.labels.some(label => label.name === APPROVED)) return '';
    number = parent.number;
  }
  const target = { ...repo, issue_number: number, per_page: 100 };
  const comments = await github.paginate(github.rest.issues.listComments, target);
  const design = comments.filter(comment => comment.user?.login === BOT && comment.body?.startsWith(DESIGN)).pop();
  // The same rules as in implement.yml. If the newest design is hidden, a newer one was deleted.
  if (!design || design.minimized) return '';
  const events = await github.paginate(github.rest.issues.listEvents, target);
  const approval = events.filter(event => event.event === 'labeled' && event.label?.name === APPROVED).pop();
  return approval && Date.parse(design.updated_at) <= Date.parse(approval.created_at) ? design.body : '';
}

/**
 * Checks the table from the agent, and works out the result. Throws if a criterion is missing, unknown or repeated.
 * The agent sometimes writes its remarks below the table. They are returned too, so that nothing it wrote is lost.
 */
function judge(table, { criteria, partial }) {
  const rows = [];
  const other = [];
  let inTable = false;
  for (const line of table.replace(/\r\n/g, '\n').split('\n')) {
    const text = line.trim();
    const match = text.match(/^\|\s*\**(AC\d+)\**\s*\|\s*([^|]+?)\s*\|\s*([^\s|].*?)\s*\|?$/);
    if (match) rows.push({ id: match[1], result: match[2].replace(/\*/g, '').trim().toLowerCase(), evidence: match[3].trim() });
    if (match || /^\|\s*Criterion\s*\||^\|[\s:|-]+$/i.test(text)) { inTable = true; continue; }
    const remarksHeading = /^\W*remarks\W*$/i.test(text);
    // As in Markdown, a table ends at an empty line, a heading, a list or a quote.
    if (text === '' || /^(?:#|>|[-*+]\s|\d+[.)]\s)/.test(text) || remarksHeading) inTable = false;
    // A row that cannot be read may hide a bad result, so it stops the save. Outside code, a pipe is always seen as a row.
    const row = text.replace(/`[^`]*`/g, '').includes('|');
    if (row || (inTable && /\bAC\d+\b/.test(text))) throw new Error(`A row cannot be read: ${text.slice(0, 100)}`);
    // The comment has its own heading for the remarks.
    if (!remarksHeading) other.push(line);
  }
  const ids = rows.map(row => row.id);
  const missing = criteria.filter(id => !ids.includes(id));
  const unknown = ids.filter(id => !criteria.includes(id));
  if (missing.length > 0) throw new Error(`No verdict for ${missing.join(', ')}`);
  if (unknown.length > 0) throw new Error(`Verdict for criteria that do not exist: ${unknown.join(', ')}`);
  if (ids.length !== criteria.length) throw new Error('A criterion has more than one verdict');
  for (const row of rows) {
    if (!RESULTS.includes(row.result) && !(partial && row.result === LATER)) throw new Error(`${row.id} has a result that is not allowed: ${row.result}`);
  }
  const result = RESULTS.find(name => rows.some(row => row.result === name));
  if (!result) throw new Error('The pull request builds none of the criteria');
  rows.sort((a, b) => criteria.indexOf(a.id) - criteria.indexOf(b.id));
  return { rows, result, other: other.join('\n').trim() };
}

/** The comment with the verdict. The first line is for the policy check. */
function writeComment({ rows, result, other }, { pull, issue, partial, fingerprint }, remarks, run) {
  const facts = { result, commit: pull.head.sha, issue, partial, requirement: fingerprint };
  const notes = [other, remarks].filter(Boolean).join('\n\n');
  const cell = text => text.replace(/\\?\|/g, '\\|');
  return [
    `${VERDICT}${JSON.stringify(facts)} -->`, `# Acceptance review: ${result}`, '',
    '| Criterion | Result | Evidence |', '|---|---|---|',
    ...rows.map(row => `| ${row.id} | ${row.result === 'not met' ? '**not met**' : row.result} | ${cell(row.evidence)} |`), '',
    ...(notes ? ['**Also worth a look:**', '', notes, ''] : []),
    '---', '',
    `An agent compared commit ${pull.head.sha} with the ${partial ? 'part of the ' : ''}approved requirement on #${issue}. It read the code and the tests but did not run them, and it approves nothing. ` +
    'After a new commit or a changed requirement, write `/acceptance` in a comment of its own to get a new review. ' +
    `[Workflow run](${run})`,
  ].join('\n');
}

module.exports = { BOT, VERDICT, readRequirement, findReview, judge, writeComment };
