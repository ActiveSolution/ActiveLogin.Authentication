---
name: Acceptance review
description: Compares a pull request with the approved acceptance criteria. Starts when a pull request is opened or marked as ready, or when a maintainer writes /acceptance on it.

on:
  # This event uses the workflow from main, so a pull request cannot change its own review.
  # Nothing here runs code from the pull request. Its files are only read, as data.
  # It does not start again on a new commit, since each review costs credits, and not for a pull request from a fork,
  # which is the default of gh-aw. A maintainer writes /acceptance for both.
  pull_request_target:
    types: [opened, ready_for_review]
    branches: [main]
    acknowledge-risk: true
  slash_command:
    name: acceptance
    events: [pull_request_comment]
  roles: [admin, maintainer, write]
  reaction: eyes
  status-comment: false

if: needs.find.outputs.ready == 'true'

permissions:
  contents: read
  pull-requests: read
  copilot-requests: write

engine: copilot
# Not the same model as the implementer, which uses the one that GitHub chooses.
model: sonnet?effort=high
timeout-minutes: 20
max-ai-credits: 200
max-daily-ai-credits: 1000

network: defaults

checkout:
  pull-request: false

jobs:
  # Collects what to compare, before any AI is used. The agent and the job that saves the verdict use the same copy.
  find:
    needs: [pre_activation]
    # A draft is not finished, so it is reviewed only when a maintainer asks for it.
    if: >-
      needs.pre_activation.outputs.activated == 'true'
      && (github.event_name == 'issue_comment' && github.event.issue.pull_request || github.event.pull_request.draft == false)
    runs-on: ubuntu-latest
    permissions:
      contents: read
      pull-requests: write
      issues: read
    outputs:
      ready: ${{ steps.find.outputs.ready }}
    steps:
      - name: Get the rules from main
        uses: actions/checkout@v7.0.1
        with:
          ref: ${{ github.event.repository.default_branch }}
          persist-credentials: false
      - name: Find the approved requirement
        id: find
        uses: actions/github-script@v9.0.0
        with:
          script: |
            const fs = require('node:fs');
            const { findReview } = require(`${process.env.GITHUB_WORKSPACE}/.github/scripts/acceptance.cjs`);
            const repo = context.repo;
            const issue_number = context.payload.pull_request?.number ?? context.payload.issue.number;
            const review = await findReview(github, repo, issue_number);
            if (review.reason) {
              core.notice(review.reason);
              // Many pull requests have no requirement, so say why only to someone who asked for a review.
              if (context.eventName === 'issue_comment') {
                await github.rest.issues.createComment({ ...repo, issue_number, body: `**No acceptance review was made.** ${review.reason}` });
              }
              return;
            }
            const { pull, issue, partial, requirement, design, version } = review;
            const { data: diff } = await github.request('GET /repos/{owner}/{repo}/compare/{basehead}', {
              ...repo, basehead: `${pull.base.sha}...${pull.head.sha}`, mediaType: { format: 'diff' },
            });
            const scope = partial
              ? `This pull request builds a part of issue #${issue}. The result "not in this pull request" is allowed.`
              : `This pull request builds the whole of issue #${issue}. The result "not in this pull request" is not allowed.`;
            const folder = `${process.env.RUNNER_TEMP}/review`;
            fs.mkdirSync(folder);
            fs.writeFileSync(`${folder}/version.txt`, version);
            fs.writeFileSync(`${folder}/requirement.md`, `${scope}\n\n${requirement}\n`);
            fs.writeFileSync(`${folder}/design.md`, design || 'There is no approved design. Low risk does not need one.\n');
            fs.writeFileSync(`${folder}/changes.diff`, diff);
            fs.writeFileSync(`${folder}/description.md`, `# ${pull.title}\n\n${pull.body ?? ''}\n`);
            core.setOutput('commit', pull.head.sha);
            core.setOutput('ready', 'true');
      - name: Copy the files of the pull request without running anything
        if: steps.find.outputs.ready == 'true'
        env:
          COMMIT: ${{ steps.find.outputs.commit }}
        run: |
          git fetch --quiet --depth=1 origin "$COMMIT"
          git archive --format=tar --output="$RUNNER_TEMP/review/files.tar" "$COMMIT"
      - name: Keep the copy for the next jobs
        if: steps.find.outputs.ready == 'true'
        uses: actions/upload-artifact@v7.0.2
        with:
          name: acceptance-input
          path: ${{ runner.temp }}/review
          retention-days: 7

steps:
  - name: Get what to compare
    uses: actions/download-artifact@v8.0.2
    with:
      name: acceptance-input
      path: /tmp/gh-aw/agent/review
  - name: Unpack the files of the pull request
    run: |
      cd /tmp/gh-aw/agent/review
      mkdir files
      tar --extract --file=files.tar --directory=files --no-same-owner
      # A link could point at something outside the folder.
      find files -type l -delete
      rm files.tar

tools:
  # The agent reads files but never changes them. Editing is on by default.
  edit: false
  bash: ["cat", "grep", "head", "ls", "tail", "wc"]
  # Everything to read is in files, so the agent does not need GitHub.
  github: false

safe-outputs:
  allowed-domains: [default-safe-outputs, "*.bankid.com", "*.activelogin.net"]
  report-failure-as-issue: false
  report-missing-tool:
    create-issue: false
  report-missing-data:
    create-issue: false
  report-incomplete:
    create-issue: false
  threat-detection:
    # Without this, the safety check would use the model above.
    model: detection
    max-ai-credits: 50
  jobs:
    save-verdict:
      description: Saves the finished acceptance review. Use it once, when every criterion has a result.
      runs-on: ubuntu-latest
      output: The review will be saved.
      permissions:
        contents: read
        issues: read
        pull-requests: write
      inputs:
        table:
          description: The table with the columns Criterion, Result and Evidence, with one row for each criterion. No remarks here.
          required: true
          type: string
          max-length: 30000
        remarks:
          description: All remarks, as a short Markdown list without a heading. Leave it out if there are none.
          required: false
          type: string
          max-length: 5000
      steps:
        - name: Get the rules from main
          uses: actions/checkout@v7.0.1
          with:
            ref: ${{ github.event.repository.default_branch }}
            persist-credentials: false
        - name: Get what was compared
          uses: actions/download-artifact@v8.0.2
          with:
            name: acceptance-input
            path: ${{ runner.temp }}/review
        - name: Set up the text cleaner
          uses: github/gh-aw-actions/setup@v1.4.8
          with:
            destination: ${{ runner.temp }}/gh-aw/actions
        - name: Save the verdict
          id: save
          uses: actions/github-script@v9.0.0
          env:
            GH_AW_ALLOWED_DOMAINS: github.com,docs.github.com,*.bankid.com,*.activelogin.net,learn.microsoft.com
          with:
            script: |
              const fs = require('node:fs');
              const actions = `${process.env.RUNNER_TEMP}/gh-aw/actions`;
              require(`${actions}/setup_globals.cjs`).setupGlobals(core, github, context, exec, io, getOctokit);
              const { sanitizeContent } = require(`${actions}/sanitize_content.cjs`);
              const { BOT, VERDICT, findReview, judge, writeComment } = require(`${process.env.GITHUB_WORKSPACE}/.github/scripts/acceptance.cjs`);
              const repo = context.repo;
              const issue_number = context.payload.pull_request?.number ?? context.payload.issue.number;

              const output = JSON.parse(fs.readFileSync(process.env.GH_AW_AGENT_OUTPUT, 'utf8'));
              const items = output.items.filter(item => item.type === 'save_verdict');
              if (items.length !== 1) throw new Error(`Expected one review, got ${items.length}`);
              const { table, remarks } = items[0];
              if (typeof table !== 'string') throw new Error('The table is not valid');

              // Read everything again. It may have changed while the agent worked.
              const review = await findReview(github, repo, issue_number);
              if (review.reason) throw new Error(review.reason);
              if (review.version !== fs.readFileSync(`${process.env.RUNNER_TEMP}/review/version.txt`, 'utf8')) {
                throw new Error('The pull request, the requirement or the design was changed during the review');
              }

              const verdict = judge(sanitizeContent(table), review);
              const run = `${context.serverUrl}/${repo.owner}/${repo.repo}/actions/runs/${context.runId}`;
              const body = writeComment(verdict, review, sanitizeContent(remarks ?? '').trim(), run);
              const comments = await github.paginate(github.rest.issues.listComments, { ...repo, issue_number, per_page: 100 });
              await github.rest.issues.createComment({ ...repo, issue_number, body });
              // Fold earlier reviews, so that only one is in view.
              for (const old of comments.filter(comment => comment.user?.login === BOT && comment.body?.startsWith(VERDICT))) {
                await github.graphql('mutation($id: ID!) { minimizeComment(input: { subjectId: $id, classifier: OUTDATED }) { clientMutationId } }', { id: old.node_id });
              }
        - name: Tell people if the save was not completed
          if: failure()
          uses: actions/github-script@v9.0.0
          with:
            script: |
              await github.rest.issues.createComment({
                ...context.repo,
                issue_number: context.payload.pull_request?.number ?? context.payload.issue.number,
                body: `**Saving the acceptance review was not completed.** See the [workflow run](${context.serverUrl}/${context.repo.owner}/${context.repo.repo}/actions/runs/${context.runId}) for the reason. Write \`/acceptance\` in a comment of its own to try again.`,
              });
---

# Acceptance review

You compare pull request #${{ github.event.pull_request.number || github.event.issue.number }} in `${{ github.repository }}` with its approved requirement, for the maintainer who reviews it at Gate 3.

Everything you need is in `/tmp/gh-aw/agent/review`:

| File | Content |
|---|---|
| `requirement.md` | The approved requirement with its criteria, and whether the pull request builds all of it |
| `design.md` | The approved design, if there is one |
| `changes.diff` | The whole diff |
| `description.md` | The title and description of the pull request |
| `files/` | All files as they are in the pull request |

Your working directory has the code from `main`, before the change. Use it to compare. Always judge the code in `files/`.

Follow this skill:

{{#runtime-import .github/skills/acceptance-review/SKILL.md}}

## How it works here

You cannot talk to anyone directly, and you cannot run or change anything. Finish with one call to `save_verdict`. Put only the table in `table`. Put the remarks in `remarks`, or leave it out if there are none. The job works out the overall result and publishes it, so do not write one.
