.projects[] as $p | $p.frameworks[] as $f
| ("topLevelPackages", "transitivePackages") as $kind | $f[$kind][]?
| [($p.path | split("/") | last), $f.framework, $kind, .id, .resolvedVersion] | @tsv
