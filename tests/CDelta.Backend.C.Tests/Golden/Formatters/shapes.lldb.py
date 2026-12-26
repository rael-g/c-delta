import json
import sys
import lldb

MAX_ELEMENTS = 1000
MAX_TEXT = 4096
ERRORS = {1: "Missing"}
STRINGS = {"cd_T_slice_const_uint8_t"}
SLICES = {"cd_T_slice_int32_t"}
OPTIONALS = {"cd_T_optional_int32_t"}
RESULTS = {"cd_T_result_int32_t"}
UNIONS = {"cd_T_union_Gen_U__f053f90c": ["Gen.A", "Gen.B"]}
ENUMS = {"cd_T_Gen_Color__60e9b1fb": ("Gen.Color", {0: "Red", 1: "Green", 2: "Blue"})}


def _text(valobj):
    valobj = valobj.GetNonSyntheticValue()
    address = valobj.GetChildMemberWithName('ptr').GetValueAsUnsigned(0)
    length = valobj.GetChildMemberWithName('len').GetValueAsSigned(0)
    if length <= 0 or address == 0:
        return ''
    shown = min(length, MAX_TEXT)
    error = lldb.SBError()
    raw = valobj.GetProcess().ReadMemory(address, shown, error)
    if not error.Success():
        return '<unreadable>'
    text = raw.decode('utf-8', errors='replace')
    return text + '...' if length > shown else text


def _show(valobj):
    summary = valobj.GetSummary()
    if summary is not None:
        return summary
    value = valobj.GetValue()
    if value is not None:
        return value
    fields = ['%s = %s' % (child.GetName(), _show(child)) for child in valobj]
    return '{' + ', '.join(fields) + '}'


def string_summary(valobj, internal_dict):
    return json.dumps(_text(valobj), ensure_ascii=False)


def slice_summary(valobj, internal_dict):
    return 'len = %d' % valobj.GetNonSyntheticValue().GetChildMemberWithName('len').GetValueAsSigned(0)


class SliceChildren:
    def __init__(self, valobj, internal_dict):
        self.valobj = valobj

    def update(self):
        raw = self.valobj.GetNonSyntheticValue()
        self.address = raw.GetChildMemberWithName('ptr').GetValueAsUnsigned(0)
        self.length = min(raw.GetChildMemberWithName('len').GetValueAsSigned(0), MAX_ELEMENTS)
        self.element = raw.GetChildMemberWithName('ptr').GetType().GetPointeeType()
        self.size = self.element.GetByteSize()
        return False

    def num_children(self):
        return max(self.length, 0)

    def has_children(self):
        return self.length > 0

    def get_child_index(self, name):
        return int(name.strip('[]'))

    def get_child_at_index(self, index):
        if index < 0 or index >= self.length:
            return None
        return self.valobj.CreateValueFromAddress('[%d]' % index, self.address + index * self.size, self.element)


def optional_summary(valobj, internal_dict):
    raw = valobj.GetNonSyntheticValue()
    if raw.GetChildMemberWithName('has').GetValueAsUnsigned(0) == 0:
        return 'None'
    return _show(raw.GetChildMemberWithName('value'))


def result_summary(valobj, internal_dict):
    raw = valobj.GetNonSyntheticValue()
    code = raw.GetChildMemberWithName('err').GetValueAsUnsigned(0)
    if code == 0:
        return 'Ok(%s)' % _show(raw.GetChildMemberWithName('value'))
    return 'Err(%s)' % ERRORS.get(code, code)


def union_summary(valobj, internal_dict):
    raw = valobj.GetNonSyntheticValue()
    tag = raw.GetChildMemberWithName('tag').GetValueAsUnsigned(0)
    members = UNIONS[raw.GetType().GetName()]
    if not 0 < tag <= len(members):
        return 'tag %d' % tag
    payload = raw.GetChildMemberWithName('payload').GetChildMemberWithName('m%d' % (tag - 1))
    return '%s(%s)' % (members[tag - 1], _show(payload))


def enum_summary(valobj, internal_dict):
    raw = valobj.GetNonSyntheticValue()
    name, cases = ENUMS[raw.GetType().GetName()]
    number = raw.GetValueAsSigned(0)
    if number in cases:
        return cases[number]
    number = raw.GetValueAsUnsigned(0)
    return cases.get(number, '%s(%d)' % (name, number))


def _summary(debugger, function, name, options=''):
    debugger.HandleCommand('type summary add -w cdelta %s -F %s.%s %s' % (options, __name__, function, name))


def __lldb_init_module(debugger, internal_dict):
    internal_dict[__name__] = sys.modules[__name__]
    for name in STRINGS:
        _summary(debugger, 'string_summary', name)
    for name in SLICES:
        _summary(debugger, 'slice_summary', name, '-e')
        debugger.HandleCommand('type synthetic add -w cdelta -l %s.SliceChildren %s' % (__name__, name))
    for name in OPTIONALS:
        _summary(debugger, 'optional_summary', name)
    for name in RESULTS:
        _summary(debugger, 'result_summary', name)
    for name in UNIONS:
        _summary(debugger, 'union_summary', name)
    for name in ENUMS:
        _summary(debugger, 'enum_summary', name)
    debugger.HandleCommand('type category enable cdelta')