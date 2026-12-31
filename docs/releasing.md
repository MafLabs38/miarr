# Releasing

- `develop` is the integration branch: one squash commit per pull request, whose title is a Conventional Commit.
- `main` is production: a release pull request from `develop`, merged with a **merge commit** (a squash would hide the `feat` and `fix` commits).
- On a push to `main`, semantic-release reads the commits since the last `v*` tag, creates the tag and the GitHub release, and the CI publishes
  `ghcr.io/maflabs38/miarr:<version>` (and `latest`). A push to `develop` publishes `:develop`. Before 1.0, a breaking change releases a minor version.

## The seed tag

Without a tag to count from, the first release would be `1.0.0` and could not be undone. `v0.0.0` is created once, on the initial commit of
`main`, and the release job refuses to run without a `v*` tag.
