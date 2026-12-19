[x] complete ui redesign including styles for themes.
[x] remove any mention of family or the need to support other users with access to the data.
[x] import balance and display it for the account.
[] update constitution to make sure the seed.sql is updated when database migrations are created.
[x] support creating a budget via categories.
[] support proper identity provider such as entraid, google and facebook.
[] on transaction import support selecting/deselecting so not all transactions are imported.
[] on transaction import turn in to a wizard so that category view can be reviewed on a different screen.
[] allow the edit and deletion of individual transaction after they have been imported.
[] use ai to help build out a category rule engine.  ai may not be the best fit for identifying category mapping at runtime.
[] determine the best way to protect data.  master key in keyvault, but what about family specific data encryption key.  database feels a better location for that.  is it best practice?
[] what do i need to do to be compliant with regulations and best practice for storing transaction data?
[] are there any awards i can get that are low barriers of entry.  e.g. dont need many or any customers to win.
[] do i need to put the transaction import off to a background process or thread?  especially when categorization is part of the import.
[x] make sure Title Case rule has been retrofitted.
[x] make sure the constitution recognises % and $ inputs and proper validation occurs
[x] address the poor ux for the delete confirmation in categories
[x] on the mortgages page it currently asks for first payment date.  but it should be load start date.
[] need to have resiliance in the front end if the server is not available
[] need to have resiliance on the server if the database is not available
[x] run converge over the entire workspace to enforce compliance.
[x] remove name from mortgage and just require linking to an account.  use the account name as the name of the mortgage.
[x] improve ui around saved transaction import settings.  viewing, creating new, button labels is all a bit confusing.
[] implement bread crumbs rather than standard buttons
[] create the ability to delete an account.
[] investigate why mortgage forecast apperas to flattern out in graph in the middle
[x] make it manditory that a mortgate has an acocunt.  this is so that there is no confusion in liability calculations.
[x] add a system asset called "Cash at Bank" that sums all the account's positive cash balances including negative balance + positive available balance that takes it over zero. this line item can not be deleted. this can not be negative.
[] fix up the open api specification at /openapi/v1.json so that it is complete and correct.  it must be professional, covers scenarios and provides examples.
- Response bodies: there are no response schemas.
- Errors: the 400, 401, 403, 404, 429 and other error responses and their ProblemDetails shape aren't described.
- Authentication: nothing registers a security scheme, so it doesn't say - which endpoints need a signed-in user or the administrator role.
- Anti-forgery header: every POST, PUT, PATCH and DELETE under /api requires - X-CSRF-TOKEN, which is checked in custom middleware the generator can't see.
- File upload: POST /api/accounts/{accountId}/import-reviews reads the form by hand and has no Accepts, so its request body won't appear.
- Health checks: /health/live and /health/ready aren't normally included.
[] on the accounts screen show the cash at bank value for each account.  that is balance + available balance.
[x] support multiple accounts for income and expenses in assets.
[] on the account transactions screen.  remove the "load more" button when scrolling the transactions list.  when we get to the bottom, automatically load more.
[] add property valuations using https://propradar.com.au/developers#pricing
[x] The Entity Framework tools version '10.0.14' is older than that of the runtime '10.0.16'. Update the tools for the latest features and bug fixes.
[x] Add the ability to put a note on a transaction in the budget screen. this can be used to explain what a description might mean.  e.g. "SHRI DURGA ENTERPR ALTONA NORTH" is the Liberty Service Station where we sometimes get end of week treats.  this note is to be visible and editable on every transaction that matches by stage 1 and 2 of the classification process.
[] order the categories in the budget screen top being the category with the highest amount, sums include its sub categories.  down to bottom with the least.  where the amount is equal, go in alphabetical order of description.  include the direct category in the ordering so that it may not always be at the top of the list.
[] improve the ui of the budget main screen.  show a pie chart or donut chart with the amount allocation across the categories per each screen.
[] change the label on the budget relearn button to "Recategorize".
[] when scrolling through transactions or categories on the budget screen.  keep everything above the categories or transactions list on screen.  the scrolling area must be below that.
[x] bug: i moved a transaction from to unallocated from something else.  it removed it from the category it was allocated to.  i have a different transaction with the same descrption allocated to a different category.  when i clicked the relearn button.  i expected the transaction i just unallocated to move to the other category.  it remained in unallocated.
[] bug: test run data isn't showing up in test-runs.json