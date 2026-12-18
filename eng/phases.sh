# Sourced by the scripts that print the time of each phase at the end of a run.

phase_times=""

phases_begin() {
    phase_times="$1"
    : > "$phase_times"
}

phase() {
    local name="$1" began status=0
    shift
    began="$(date +%s.%N)"
    "$@" || status=$?
    LC_ALL=C awk -v began="$began" -v ended="$(date +%s.%N)" -v name="$name" \
        'BEGIN { printf "%.1f %s\n", ended - began, name }' >> "$phase_times"
    return "$status"
}

phases_report() {
    echo "phases (seconds):"
    cat "$phase_times"
}
