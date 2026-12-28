# Changelog

## [1.4.0](https://github.com/Hissal/Closures/compare/1.3.0...1.4.0) (2026-12-28)


### Features

* add closure maps that give each key one delegate ([#53](https://github.com/Hissal/Closures/issues/53)) ([bd00ba4](https://github.com/Hissal/Closures/commit/bd00ba4b60b26ba18f91c8d6e368b791ea3bcf10))


### Documentation

* record the Unity results for closure maps ([#55](https://github.com/Hissal/Closures/issues/55)) ([c058659](https://github.com/Hissal/Closures/commit/c058659576511d49ee0c34ebff77796a3e05e43f))

## [1.3.0](https://github.com/Hissal/Closures/compare/1.2.1...1.3.0) (2026-12-23)


### Features

* add AnyClosure, a closure that hides its context type ([#43](https://github.com/Hissal/Closures/issues/43)) ([d3f06a2](https://github.com/Hissal/Closures/commit/d3f06a27bd08e58b472067dee57e3226009d1198))
* mark Closures.Anonymous obsolete ([#47](https://github.com/Hissal/Closures/issues/47)) ([88df9ab](https://github.com/Hissal/Closures/commit/88df9ab4e1c4341c779175e4e0271dd813a01630))
* warn when a lent delegate is probably called too late ([28c7890](https://github.com/Hissal/Closures/commit/28c78907464a6acfe88166b99518dbc60105d08d))


### Bug Fixes

* explain more Scoped calls that cannot compile ([28c7890](https://github.com/Hissal/Closures/commit/28c78907464a6acfe88166b99518dbc60105d08d))
* keep AnyClosure type-safe in a data race ([#49](https://github.com/Hissal/Closures/issues/49)) ([e7606f7](https://github.com/Hissal/Closures/commit/e7606f7c296ad59362bd2624690efb336339dfac))
* keep caller info when a method is called with Scoped ([28c7890](https://github.com/Hissal/Closures/commit/28c78907464a6acfe88166b99518dbc60105d08d))


### Documentation

* update the AnyClosure timings in the README ([#50](https://github.com/Hissal/Closures/issues/50)) ([834a6de](https://github.com/Hissal/Closures/commit/834a6decf8a941e19881c33084351d7b4495c215))

## [1.2.1](https://github.com/Hissal/Closures/compare/1.2.0...1.2.1) (2026-12-17)


### Bug Fixes

* keep the ref argument change in AnonymousClosureFunc.TryInvoke ([daf4113](https://github.com/Hissal/Closures/commit/daf4113240ef7bfd1ca2b3f37b0d032f0eab006e))
* make InvokableAs require a matching return type ([daf4113](https://github.com/Hissal/Closures/commit/daf4113240ef7bfd1ca2b3f37b0d032f0eab006e))
* make Is accept a derived context type, as the conversion does ([daf4113](https://github.com/Hissal/Closures/commit/daf4113240ef7bfd1ca2b3f37b0d032f0eab006e))
* make Is accept a variant delegate, as the conversion does ([daf4113](https://github.com/Hissal/Closures/commit/daf4113240ef7bfd1ca2b3f37b0d032f0eab006e))
* make TryInvoke fail, not throw, for a non-generic delegate type ([daf4113](https://github.com/Hissal/Closures/commit/daf4113240ef7bfd1ca2b3f37b0d032f0eab006e))
* make TryInvoke fail, not throw, when the delegate takes no argument ([daf4113](https://github.com/Hissal/Closures/commit/daf4113240ef7bfd1ca2b3f37b0d032f0eab006e))


### Documentation

* fix the README TryInvoke example that did not compile ([daf4113](https://github.com/Hissal/Closures/commit/daf4113240ef7bfd1ca2b3f37b0d032f0eab006e))

## [1.2.0](https://github.com/Hissal/Closures/compare/1.1.0...1.2.0) (2026-12-15)


### Features

* add ClosureActionSlot and ClosureFuncSlot for repeated calls ([#31](https://github.com/Hissal/Closures/issues/31)) ([1dd9b44](https://github.com/Hissal/Closures/commit/1dd9b442996ef243dd46952ad5a14bcdf06bee07))
* add Once for closures that are called once, later ([#29](https://github.com/Hissal/Closures/issues/29)) ([0039ba7](https://github.com/Hissal/Closures/commit/0039ba7bd068fc1572211f1b30974ebb72875973))
* add Scoped, backed by a source generator ([#33](https://github.com/Hissal/Closures/issues/33)) ([00af504](https://github.com/Hissal/Closures/commit/00af50428dcb27df02bf7c2659eb0ba585ab3993))
* add ToAction and ToFunc, and mark AsAction and AsFunc obsolete ([#32](https://github.com/Hissal/Closures/issues/32)) ([ead0d3a](https://github.com/Hissal/Closures/commit/ead0d3ab6d0327c4b47e0f7f7ae818fd955e6dd0))
* add UseScoped for passing closures without allocating ([#28](https://github.com/Hissal/Closures/issues/28)) ([f7f2dbb](https://github.com/Hissal/Closures/commit/f7f2dbb72b6be3883d713ac1e3d23ea3fd593433))


### Bug Fixes

* bind AsAction and AsFunc to the context they were given ([#20](https://github.com/Hissal/Closures/issues/20)) ([ec5d667](https://github.com/Hissal/Closures/commit/ec5d66705bc3027569166832d26cfc132d26423e))
* let TryInvoke rethrow exceptions thrown by the delegate ([#22](https://github.com/Hissal/Closures/issues/22)) ([6833b27](https://github.com/Hissal/Closures/commit/6833b273b47e96b43a8c5d753b0f3168811a83b4))
* make HandleAll and HandleNone do what their names say ([#21](https://github.com/Hissal/Closures/issues/21)) ([43f2d9e](https://github.com/Hissal/Closures/commit/43f2d9e86d78db9596f87c47b543c8fa658a9ab0))
* stop closure creation from allocating under IL2CPP ([#27](https://github.com/Hissal/Closures/issues/27)) ([1302759](https://github.com/Hissal/Closures/commit/1302759cd6a5cae46455e04b0e947ce08a770b98))


### Documentation

* **unity:** replace UPM package with NuGetForUnity install ([#12](https://github.com/Hissal/Closures/issues/12)) ([e21b352](https://github.com/Hissal/Closures/commit/e21b3523625ca018892a5cda71b518fa52020c4f))


### Build System

* stop building the generator twice in parallel ([#35](https://github.com/Hissal/Closures/issues/35)) ([a4fd152](https://github.com/Hissal/Closures/commit/a4fd1528105c284a8e34a23de4401a7ed7da382a))

## [1.1.0](https://github.com/Hissal/Closures/compare/1.0.0...1.1.0) (2026-12-14)


### Features

* add net9.0 target to keep ref closures on .NET 9 ([#15](https://github.com/Hissal/Closures/issues/15)) ([9701987](https://github.com/Hissal/Closures/commit/9701987f6bd2b6b18d8d78704071fbf691e66654))
* target netstandard2.0 and netstandard2.1 for Unity via NuGetForUnity ([1f58978](https://github.com/Hissal/Closures/commit/1f58978ec539869e51cf36890e26b97cc2f2793c))


### Code Refactoring

* restructure into src, tests and sandbox folders ([4ec3b87](https://github.com/Hissal/Closures/commit/4ec3b87daabb0e6efffcc49bf03404c6619a68df))


### Build System

* centralize build configuration and target .NET 10 ([a6a6836](https://github.com/Hissal/Closures/commit/a6a68367d96c4f3d70e6b5c3e044659781fc6920))
* **deps:** update packages and move tests to Microsoft.Testing.Platform ([b1958c6](https://github.com/Hissal/Closures/commit/b1958c63f8032ce0610591d807afb86abe508849))
