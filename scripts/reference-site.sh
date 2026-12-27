#!/bin/sh
# Writes the root of the published API reference, the gh-pages branch, from the versions in it:
# an index.html listing each release's reference, newest first, latest/ sending a reader to the
# newest release's, and .nojekyll, so GitHub Pages serves DocFX's files as they are. A version is
# a folder named X.Y.Z, or X.Y.Z-suffix for a pre-release, which latest/ never names. The release
# workflow (.github/workflows/reference.yml) runs it after adding a release's folder.
#
#   scripts/reference-site.sh <site>   # sh scripts/reference-site.sh gh-pages
set -eu
site=$1
cd "$site"
versions=$(find . -mindepth 1 -maxdepth 1 -type d -printf '%f\n' |
  grep -E '^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$' | sort -rV || true)
latest=$(printf '%s\n' "$versions" | grep -E '^[0-9]+\.[0-9]+\.[0-9]+$' | head -n 1 || true)

touch .nojekyll
{
  cat <<'EOF'
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>proptastic for .NET: API reference</title>
<style>
body { font-family: system-ui, sans-serif; max-width: 40rem; margin: 3rem auto; padding: 0 1rem;
  line-height: 1.5; }
</style>
</head>
<body>
<h1>proptastic for .NET: API reference</h1>
<p>The API reference of the <code>Proptastic</code> and <code>Proptastic.Zones</code> packages,
one for each release, built from their <code>///</code> doc comments. The guides are at
<a href="https://docs.proptastic.io/">docs.proptastic.io</a>.</p>
EOF
  if [ -z "$versions" ]; then
    echo '<p>No release yet: each release adds its reference here.</p>'
  else
    echo '<ul>'
    for version in $versions; do
      if [ "$version" = "$latest" ]; then
        echo "<li><a href=\"$version/\">$version</a> (latest)</li>"
      else
        echo "<li><a href=\"$version/\">$version</a></li>"
      fi
    done
    echo '</ul>'
  fi
  echo '</body>'
  echo '</html>'
} >index.html

rm -rf latest
if [ -n "$latest" ]; then
  mkdir latest
  cat >latest/index.html <<EOF
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>proptastic for .NET: API reference $latest</title>
<link rel="canonical" href="../$latest/">
<meta http-equiv="refresh" content="0; url=../$latest/">
</head>
<body>
<p>The latest release's reference is <a href="../$latest/">$latest</a>.</p>
</body>
</html>
EOF
fi
