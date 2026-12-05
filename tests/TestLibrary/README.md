# Test parts

The parts the tests and the two samples are built from (ADR 0023, step P3). Tests load this folder before the bundled
`library/` (which keeps the symbols, function types, product groups, plot frames and title blocks), so they do not depend
on the bundled parts, which are rebuilt one by one (P11). Change a part here only for a test.
