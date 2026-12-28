# Contributing

Thank you for helping! English or German, both are fine.

**Never post private things:** no Paperless token, no real letters, no private addresses. Issues, pictures and commits are public. Examples are made up, for example Erika Muster and `example.com`.

## Without code

- **Something does not work:** [report it](https://github.com/tomctl/scan-editor/issues/new/choose). Version, scanner model and the exact message help most.
- **Your scanner works, or does not:** tell us the model. Most devices have only been simulated so far.
- **Ideas:** open an issue, or vote for one with 👍. The question is always: does it save clicks with a large archive?
- **Security problems:** not in an issue, see [Security](SECURITY.md).

## Translations

English texts are in the code, every other language is one file in `src/languages`, one line per text: `English => translation`. Keep `{0}` and `\n` as they are. To improve German, change `de.txt`. For a new language, please open an issue first.

## Code

1. For anything bigger than a small fix, open an issue first and wait for an answer, so nobody works in vain.
2. Read [Development](docs/development.md) (build, tests, what each file is for) and the rules in [CLAUDE.md](CLAUDE.md). They apply to people, too.
3. The most important ones: C# 5, only libraries that come with Windows, no extra clicks in the common case, saved data of older versions stays readable.
4. Add a test for new functions and run the parts you changed, for example `test/run.sh files state`. If you cannot run them, say so in the pull request.
5. Update `CHANGELOG.md` and the guides in English and German. If you only speak one of them, we do the other.
6. **One issue per pull request, never several in one.** Name it in the text, for example `Closes #5`. Nothing else goes in, not even tidying up along the way. Then every change can be checked, and taken back, on its own.
7. Short commits in English: "Add column chooser to list view".

Work in your own fork. Every pull request needs the approval of the maintainer and a green check before it can be merged.

AI tools are fine, as long as you have read, understood and tried out what you submit.

## License

Your contribution is published under [GPL-3.0-or-later](LICENSE), like the rest of the project. You keep the copyright to it. Only submit what you wrote yourself or what may be used under this license, and name the source of code from others.
