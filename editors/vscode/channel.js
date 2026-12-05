"use strict";

const headerEnd = Buffer.from("\r\n\r\n");
const lengthHeader = /Content-Length: *(\d+)/i;

function frame(message) {
  const body = Buffer.from(JSON.stringify(message), "utf8");
  return Buffer.concat([Buffer.from(`Content-Length: ${body.length}\r\n\r\n`, "ascii"), body]);
}

function reader(receive) {
  let pending = Buffer.alloc(0);
  return (chunk) => {
    pending = Buffer.concat([pending, chunk]);
    for (;;) {
      const end = pending.indexOf(headerEnd);
      if (end < 0) {
        return;
      }

      const declared = lengthHeader.exec(pending.subarray(0, end).toString("ascii"));
      const start = end + headerEnd.length;
      const length = declared ? Number(declared[1]) : 0;
      if (pending.length < start + length) {
        return;
      }

      const body = pending.subarray(start, start + length).toString("utf8");
      pending = pending.subarray(start + length);
      if (declared) {
        receive(JSON.parse(body));
      }
    }
  };
}

module.exports = { frame, reader };
