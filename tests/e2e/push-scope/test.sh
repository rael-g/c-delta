set -euo pipefail

scope="$(cd ../../../eng && pwd)/push-scope.sh"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
cd "$work"
git init -q .
git config user.email test@example.invalid
git config user.name test
git config commit.gpgsign false

mkdir docs src
echo one > docs/a.md
echo two > docs/b.md
echo three > src/c.c
git add .
git commit -qm base
base="$(git rev-parse HEAD)"
recorded="$(git rev-parse 'HEAD^{tree}')"

tree_after() {
    git add -A
    git commit -qm "$1"
    git rev-parse 'HEAD^{tree}'
    git reset -q --hard "$base"
}

check() {
    test "$("$scope" "${@:2}")" = "$1" || { echo "expected $1 for: ${*:2}" >&2; exit 1; }
}

check skip "$recorded" "$recorded"
check skip "$recorded"

echo more >> docs/a.md
check docs "$recorded" "$(tree_after edit-docs)"

echo new > docs/new.md
check docs "$recorded" "$(tree_after add-docs)"

git rm -q docs/b.md
check docs "$recorded" "$(tree_after delete-docs)"

echo more >> src/c.c
check full "$recorded" "$(tree_after edit-src)"

echo more >> docs/a.md
echo more >> src/c.c
check full "$recorded" "$(tree_after edit-both)"

git mv docs/a.md src/a.md
check full "$recorded" "$(tree_after rename-out-of-docs)"

echo more >> docs/a.md
docs_tree="$(tree_after edit-docs)"
echo more >> src/c.c
check full "$recorded" "$docs_tree" "$(tree_after edit-src)"

check full "" "$recorded"
