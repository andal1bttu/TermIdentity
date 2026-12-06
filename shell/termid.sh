# TermIdentity for bash / zsh (Mac, Linux, Git Bash, WSL). Source it from ~/.bashrc or ~/.zshrc:
#   source /path/to/termid.sh
# Then:  termid preset API   |   termid set --name Logs --icon dot-blue --sticker owl-calm

__termid_bin() {
  if [ -n "$TERMIDENTITY_HOME" ] && [ -x "$TERMIDENTITY_HOME/termid" ]; then echo "$TERMIDENTITY_HOME/termid"; return; fi
  if [ -n "$TERMIDENTITY_HOME" ] && [ -x "$TERMIDENTITY_HOME/termid.exe" ]; then echo "$TERMIDENTITY_HOME/termid.exe"; return; fi
  for p in "/Applications/TermIdentity.app/Contents/MacOS/termid" "$LOCALAPPDATA/Programs/TermIdentity/termid.exe"; do
    [ -x "$p" ] && { echo "$p"; return; }
  done
  command -v termid.exe || command -v termid-bin || echo termid-not-found
}

__termid_title() { [ -n "$TERMID_TAG" ] && printf '\033]0;%s\007' "$TERMID_TAG"; }

# Real OS pid of this shell. Git Bash / Cygwin $$ is not the Windows pid; /proc/$$/winpid is.
__termid_pid() { if [ -r "/proc/$$/winpid" ]; then cat "/proc/$$/winpid"; else echo $$; fi; }

termid() {
  local bin pid; bin="$(__termid_bin)"; pid="$(__termid_pid)"
  "$bin" "$@" --pid "$pid"
  local rc=$?
  case "$1" in
    set|preset) [ $rc -eq 0 ] && TERMID_TAG="$("$bin" get --pid "$pid")" && __termid_title ;;
    clear) TERMID_TAG="" ;;
  esac
  return $rc
}

# Re-assert the title after every prompt (many prompts overwrite it).
if [ -n "$ZSH_VERSION" ]; then
  autoload -Uz add-zsh-hook 2>/dev/null && add-zsh-hook precmd __termid_title
elif [ -n "$BASH_VERSION" ]; then
  case ";$PROMPT_COMMAND;" in *";__termid_title;"*) ;; *) PROMPT_COMMAND="${PROMPT_COMMAND:+$PROMPT_COMMAND;}__termid_title" ;; esac
fi
