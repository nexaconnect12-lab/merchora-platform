import { NextRequest, NextResponse } from 'next/server';
import { commandSettings, commandForm, commandError, intentStore, postSession, sameLiveSession } from '../../../../lib/command-server.ts';
import { commandApi } from '../../../../lib/command-api.ts';
import { CommandWorkflow } from '../../../../lib/command-workflow.ts';
import { commandId, CommandFailure } from '../../../../lib/command-contracts.ts';
import { sessionDeadline } from '../../../../lib/store.ts';
export const runtime = 'nodejs';
export async function POST(request: NextRequest, { params }: { params: Promise<{ sellerId: string }> }) {
  const config = commandSettings(), { sellerId } = await params; let owner: string | undefined;
  if (!commandId(sellerId)) return new NextResponse('Decision information is unavailable.', { status: 404 });
  try {
    const { handle, session } = postSession(request); owner = handle;
    const form = await commandForm(request, handle, sellerId, 'recorded-result', ['operationId']);
    const operation = form.get('operationId'); if (!commandId(operation)) throw new CommandFailure(400);
    const workflow = new CommandWorkflow(intentStore(), commandApi(config.api, session.accessToken), handle, () => sameLiveSession(handle, session));
    const value = await workflow.readback(sellerId, operation, sessionDeadline(session));
    return NextResponse.redirect(new URL('/reviews/' + sellerId + '/decision/' + value.id, config.origin), 303);
  } catch (error) { return commandError(error, owner, sellerId); }
}
