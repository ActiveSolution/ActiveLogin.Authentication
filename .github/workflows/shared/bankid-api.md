---
# Shared by the agent workflows that need facts about BankID.
# The agents read text from anyone, so they have no web access. This step fetches one fixed file for them.
# If that fails, the agent still runs, but it cannot check facts about BankID.
# Update the address when BankID publishes a new version: https://developers.bankid.com/api-references/auth--sign/overview
pre-agent-steps:
  - name: Fetch BankID's API file
    env:
      BANKID_API_FILE: https://developers.bankid.com/assets/openapi/openapi-auth-sign-6.1.11.yaml
    run: |
      file="$RUNNER_TEMP/bankid-openapi.yaml"
      if curl --fail --silent --show-error --proto '=https' --max-time 30 --max-filesize 1000000 --output "$file" "$BANKID_API_FILE" \
        && grep -q '^openapi:' "$file" && grep -q 'hintCode' "$file"; then
        mv "$file" "$GITHUB_WORKSPACE/bankid-openapi.yaml"
      else
        echo "::warning title=BankID's API file was not fetched::Check the address in .github/workflows/shared/bankid-api.md. BankID may have published a new version."
      fi
---

You have no web access, but BankID's API file is in `bankid-openapi.yaml` in the root of the repository. It has every request, response and hint code, and the number of the message that BankID recommends for most codes, such as RFA24. The texts of the messages are not in it. It is about 4,000 lines, so search it with `grep` and read the lines around what you find. If the file is missing, say so in the text that you hand in. Do not state facts about BankID that you cannot find there or in this repository.

A safety step removes every address that does not begin with `https://` from what you hand in, also inside code, and leaves a hole in the sentence. So write the scheme that opens the BankID app as `bankid:`, without slashes, and a local address as `localhost:5000`.
