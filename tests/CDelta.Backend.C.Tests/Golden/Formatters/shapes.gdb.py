import gdb

MAX_ELEMENTS = 1000
MAX_TEXT = 4096
ERRORS = {1: "Missing"}
STRINGS = {"cd_T_slice_const_uint8_t"}
SLICES = {"cd_T_slice_int32_t"}
OPTIONALS = {"cd_T_optional_int32_t"}
RESULTS = {"cd_T_result_int32_t"}
UNIONS = {"cd_T_union_Gen_U__f053f90c": ["Gen.A", "Gen.B"]}
ENUMS = {"cd_T_Gen_Color__60e9b1fb": ("Gen.Color", {0: "Red", 1: "Green", 2: "Blue"})}


def _text(value):
    length = int(value['len'])
    if length <= 0:
        return ''
    shown = min(length, MAX_TEXT)
    raw = bytes(gdb.selected_inferior().read_memory(int(value['ptr']), shown))
    text = raw.decode('utf-8', errors='replace')
    return text + '...' if length > shown else text


class StringPrinter:
    def __init__(self, value):
        self.value = value

    def to_string(self):
        return _text(self.value)

    def display_hint(self):
        return 'string'


class SlicePrinter:
    def __init__(self, value):
        self.value = value

    def to_string(self):
        return 'len %d' % int(self.value['len'])

    def children(self):
        for index in range(min(int(self.value['len']), MAX_ELEMENTS)):
            yield '[%d]' % index, self.value['ptr'][index]

    def display_hint(self):
        return 'array'


class OptionalPrinter:
    def __init__(self, value):
        self.value = value

    def to_string(self):
        if not self.value['has']:
            return 'None'
        return str(self.value['value'])


class ResultPrinter:
    def __init__(self, value):
        self.value = value

    def to_string(self):
        code = int(self.value['err'])
        if code == 0:
            return 'Ok(%s)' % self.value['value']
        return 'Err(%s)' % ERRORS.get(code, code)


class UnionPrinter:
    def __init__(self, value):
        self.value = value

    def to_string(self):
        tag = int(self.value['tag'])
        members = UNIONS[self.value.type.unqualified().name]
        if tag >= len(members):
            return 'tag %d' % tag
        return '%s(%s)' % (members[tag], self.value['payload']['m%d' % tag])


class EnumPrinter:
    def __init__(self, value):
        self.value = value

    def to_string(self):
        name, cases = ENUMS[self.value.type.unqualified().name]
        number = int(self.value)
        return cases.get(number, '%s(%d)' % (name, number))


def _printers():
    table = {}
    for name in STRINGS:
        table[name] = StringPrinter
    for name in SLICES:
        table[name] = SlicePrinter
    for name in OPTIONALS:
        table[name] = OptionalPrinter
    for name in RESULTS:
        table[name] = ResultPrinter
    for name in UNIONS:
        table[name] = UnionPrinter
    for name in ENUMS:
        table[name] = EnumPrinter
    return table


_PRINTERS = _printers()


def cdelta_lookup(value):
    printer = _PRINTERS.get(value.type.unqualified().name)
    return printer(value) if printer else None


gdb.pretty_printers.append(cdelta_lookup)