<?php
class TNA_Controller_Plugin_LayoutSwitcher extends Zend_Controller_Plugin_Abstract
{
public function preDispatch(Zend_Controller_Request_Abstract $request) //routeShutdown
    {
        //echo 'HHHHHHHHHHHHHHH';
	//Zend_Debug::dump($request,'$request'); 
        /*switch ($request->getActionName())
        {
            case 'login':
                //$this->getHelper('layout')->disableLayout();  ;
		//$this->getHelper('layout')->setLayout('UserLayout');
                break;
                case 'module2':
                $this->getHelper('layout')->setLayout('secondaryExtended1');
                break;
                // Use default Layout
        }*/ 
    }
}